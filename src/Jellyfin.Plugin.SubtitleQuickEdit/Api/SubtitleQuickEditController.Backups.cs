using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.SubtitleQuickEdit.Api.Models;
using Jellyfin.Plugin.SubtitleQuickEdit.Services;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Model.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using SubtitleQuickEdit.Core.Editing;
using SubtitleQuickEdit.Core.Storage;
using SubtitleQuickEdit.Core.Subtitles;

namespace Jellyfin.Plugin.SubtitleQuickEdit.Api;

/// <summary>
/// The backup routes of the settings page: list the backups, download, restore or delete one. Admins only. A backup
/// is named by its file name, which <see cref="BackupStore.Parse"/> checks, so a request can never name another file.
/// </summary>
public partial class SubtitleQuickEditController
{
    /// <summary>
    /// Lists every backup, grouped by subtitle file, the subtitles with the newest backups first.
    /// </summary>
    /// <response code="200">The backups.</response>
    /// <response code="403">Not an administrator.</response>
    /// <returns>One group per subtitle file.</returns>
    [HttpGet("Backups")]
    [Authorize(Policy = ElevationPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public ActionResult<IReadOnlyList<BackupGroupDto>> GetBackups()
    {
        var items = new Dictionary<string, BaseItem?>(StringComparer.Ordinal);
        var groups = new List<BackupGroupDto>();
        foreach (IGrouping<string, BackupEntry> group in NewBackupStore().List().GroupBy(e => e.ItemId + "_" + e.PathId + e.Extension, StringComparer.Ordinal))
        {
            BackupEntry newest = group.First();
            if (!items.TryGetValue(newest.ItemId, out BaseItem? item))
            {
                item = Guid.TryParse(newest.ItemId, out Guid id) ? resolver.FindVideo(id) : null;
                items[newest.ItemId] = item;
            }

            (MediaStream? stream, string? path, string? note) = FindBackedUpFile(item, newest);
            byte[]? current = path is null ? null : ReadOrNull(path);
            string? currentHash = current is null ? null : SubtitleHash.Compute(current);
            groups.Add(new BackupGroupDto
            {
                Key = group.Key,
                ItemId = newest.ItemId,
                ItemName = item is null ? null : ItemName(item),
                FileName = stream?.Path is null ? null : Path.GetFileName(stream.Path),
                StreamIndex = stream?.Index,
                Restorable = currentHash is not null,
                Note = currentHash is null && path is not null ? "The subtitle file cannot be read." : note,
                CurrentHash = currentHash,
                Backups = group.Select(e => new BackupDto
                {
                    Name = e.FileName,
                    Kind = e.Kind.ToString(),
                    Created = new DateTimeOffset(e.CreatedUtc, TimeSpan.Zero),
                    Size = e.Size,
                    SameAsCurrent = current is not null && e.Size == current.LongLength && SameContent(e.FileName, currentHash!),
                }).ToList(),
            });
        }

        return groups;
    }

    /// <summary>
    /// Downloads one backup, as it is.
    /// </summary>
    /// <param name="name">The backup's file name.</param>
    /// <response code="200">The file.</response>
    /// <response code="403">Not an administrator.</response>
    /// <response code="404">No such backup.</response>
    /// <returns>The backup's content.</returns>
    [HttpGet("Backups/{name}")]
    [Authorize(Policy = ElevationPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult GetBackup([FromRoute] string name)
    {
        byte[]? content = NewBackupStore().Read(name);
        return content is null
            ? Error(StatusCodes.Status404NotFound, "BackupNotFound", "There is no such backup.")
            : File(content, "application/octet-stream", name);
    }

    /// <summary>
    /// Puts a subtitle file back to one of its backups, byte for byte. The file as it is now is kept in the backups
    /// first, so a restore can be undone the same way.
    /// </summary>
    /// <param name="name">The backup's file name.</param>
    /// <param name="cancellationToken">Cancels reading the request body.</param>
    /// <response code="200">Restored, or the file already had that content.</response>
    /// <response code="400">The request is invalid, or the subtitle cannot be restored (the body says why).</response>
    /// <response code="403">Not an administrator.</response>
    /// <response code="404">No such backup, or its item or subtitle is gone.</response>
    /// <response code="409">The file changed since the list was loaded.</response>
    /// <response code="500">The file could not be written (the body says why).</response>
    /// <returns>The new hash.</returns>
    [HttpPost("Backups/{name}/Restore")]
    [Authorize(Policy = ElevationPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RestoreResponse>> PostRestoreBackup([FromRoute] string name, CancellationToken cancellationToken)
    {
        BackupEntry? entry = NewBackupStore().Find(name);
        if (entry is null)
        {
            return Error(StatusCodes.Status404NotFound, "BackupNotFound", "There is no such backup.");
        }

        if (Request.ContentLength > MaxRequestBytes)
        {
            return Error(StatusCodes.Status413PayloadTooLarge, "RequestTooLarge", "The request is larger than 1 MB.");
        }

        (RestoreBackupBody? body, ObjectResult? unreadable) = await ReadRequestAsync<RestoreBackupBody>(cancellationToken).ConfigureAwait(false);
        if (body is null)
        {
            return unreadable!;
        }

        if (!IsHash(body.BaseHash))
        {
            return Error(StatusCodes.Status400BadRequest, "InvalidRequest", "The request needs baseHash (SHA-256, hex).");
        }

        BaseItem? item = Guid.TryParse(entry.ItemId, out Guid itemId) ? resolver.FindVideo(itemId) : null;
        (MediaStream? stream, string? path, string? note) = FindBackedUpFile(item, entry);
        if (item is null || stream is null || path is null)
        {
            return Error(StatusCodes.Status404NotFound, "SubtitleNotFound", note ?? "The subtitle file of this backup is not in the library.");
        }

        try
        {
            RestoreResult result = NewSaveService().RestoreBackup(
                new RestoreBackupRequest(item.Id.ToString("N", CultureInfo.InvariantCulture), stream.Index, path, body.BaseHash!, entry.FileName));
            if (result.Restored)
            {
                logger.LogInformation(
                    "{User} restored subtitle {File} of item {ItemId} from the backup {Backup} ({Method}).",
                    User.Identity?.Name,
                    path,
                    item.Id,
                    entry.FileName,
                    result.Method);
            }

            foreach (string logNote in result.Notes)
            {
                logger.LogWarning("Subtitle Editor: {Note}", logNote);
            }

            return new RestoreResponse { Hash = result.Hash, Restored = result.Restored, WriteMethod = result.Method?.ToString() };
        }
        catch (RestorePointNotFoundException ex)
        {
            return Error(StatusCodes.Status404NotFound, "BackupNotFound", ex.Message);
        }
        catch (SubtitleWriteException ex)
        {
            return WriteError(ex, item.Id, stream.Index);
        }
    }

    /// <summary>
    /// Deletes one backup.
    /// </summary>
    /// <param name="name">The backup's file name.</param>
    /// <response code="204">Deleted.</response>
    /// <response code="403">Not an administrator.</response>
    /// <response code="404">No such backup.</response>
    /// <response code="500">It could not be deleted (the body says why).</response>
    /// <returns>Nothing.</returns>
    [HttpDelete("Backups/{name}")]
    [Authorize(Policy = ElevationPolicy)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult DeleteBackup([FromRoute] string name)
    {
        try
        {
            if (!NewBackupStore().Delete(name))
            {
                return Error(StatusCodes.Status404NotFound, "BackupNotFound", "There is no such backup.");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Subtitle Editor could not delete the backup {Backup}.", name);
            return Error(StatusCodes.Status500InternalServerError, "DeleteFailed", "The backup could not be deleted: " + ex.Message);
        }

        logger.LogInformation("{User} deleted the subtitle backup {Backup}.", User.Identity?.Name, name);
        return NoContent();
    }

    private static byte[]? ReadOrNull(string path)
    {
        try
        {
            return System.IO.File.ReadAllBytes(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool SameContent(string backupName, string hash)
    {
        try
        {
            byte[]? content = NewBackupStore().Read(backupName);
            return content is not null && string.Equals(SubtitleHash.Compute(content), hash, StringComparison.Ordinal);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Finds the subtitle file a backup was made of among the item's subtitle streams now, by the path part of the
    /// backup's name, so a stream index that shifted since does not matter.
    /// </summary>
    private (MediaStream? Stream, string? Path, string? Note) FindBackedUpFile(BaseItem? item, BackupEntry entry)
    {
        if (item is null)
        {
            return (null, null, "The item is no longer in the library.");
        }

        MediaStream? stream = resolver.GetSubtitleStreams(item).FirstOrDefault(s =>
            s.IsExternal
            && !string.IsNullOrEmpty(s.Path)
            && Path.IsPathRooted(s.Path)
            && string.Equals(BackupStore.PathIdOf(s.Path), entry.PathId, StringComparison.Ordinal)
            && string.Equals(Path.GetExtension(s.Path), entry.Extension, StringComparison.OrdinalIgnoreCase));
        if (stream is null)
        {
            return (null, null, entry.Kind == BackupKind.Deleted
                ? "The subtitle file was deleted. Download the backup to get it back."
                : "The item no longer has this subtitle file.");
        }

        TrackResolution resolution = resolver.Resolve(item, stream.Index);
        return resolution.Path is null ? (stream, null, resolution.Message) : (stream, resolution.Path, null);
    }
}
