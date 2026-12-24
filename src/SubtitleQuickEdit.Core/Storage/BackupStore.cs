using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using SubtitleQuickEdit.Core.Subtitles;

namespace SubtitleQuickEdit.Core.Storage;

/// <summary>
/// Keeps copies of subtitle files from before they are edited, in a folder outside the media and outside the
/// versioned plugin folder.
/// <para>
/// Files are named <c>{itemId}_{streamIndex}_{pathId}_{utc timestamp}_original.srt</c> (with the subtitle's own
/// extension: <c>.srt</c>, <c>.vtt</c>, <c>.ass</c> or <c>.ssa</c>) for the content from before the
/// very first save of a subtitle, and <c>…_save.srt</c> for the content from before each later save (only in
/// <see cref="BackupMode.OriginalPlusLastN"/>). An original backup is never overwritten or removed.
/// </para>
/// <para>
/// <c>…_restore.srt</c> files are restore points: the content at the start of an editing session, kept whatever the
/// mode (the newest three per subtitle) so that the editor's "Revert to original" can go back to it, and the content
/// from before a restore chosen on the settings page.
/// </para>
/// <para>
/// <c>…_replaced.srt</c> and <c>…_deleted.srt</c> files are subtitle files that an extracted copy replaced, and
/// extracted copies that an admin deleted. They are never pruned.
/// </para>
/// <para>
/// Nothing is removed by age unless an admin turns on automatic removal (<see cref="RemoveOlderThan"/>), and then
/// originals, replaced and deleted files only when they ask for that too.
/// </para>
/// </summary>
public sealed partial class BackupStore
{
    private const string OriginalKind = "original";
    private const string SaveKind = "save";
    private const string RestorePointKind = "restore";
    private const string ReplacedKind = "replaced";
    private const string DeletedKind = "deleted";
    private const int RestorePointsKept = 3;

    private readonly string folder;
    private readonly BackupMode mode;
    private readonly int keepLastSaves;
    private readonly IDurability durability;
    private readonly Func<DateTime> utcNow;

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupStore"/> class.
    /// </summary>
    /// <param name="folder">The backup folder; created when needed.</param>
    /// <param name="mode">Which backups to keep.</param>
    /// <param name="keepLastSaves">For <see cref="BackupMode.OriginalPlusLastN"/>, how many earlier versions to keep (at least 1).</param>
    /// <param name="durability">How backup files are fsynced; defaults to the current platform's.</param>
    public BackupStore(string folder, BackupMode mode, int keepLastSaves, IDurability? durability = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        this.folder = folder;
        this.mode = mode;
        this.keepLastSaves = Math.Max(1, keepLastSaves);
        this.durability = durability ?? PlatformServices.Current.Durability;
        utcNow = () => DateTime.UtcNow;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupStore"/> class with a fixed clock, for tests.
    /// </summary>
    /// <param name="folder">The backup folder; created when needed.</param>
    /// <param name="mode">Which backups to keep.</param>
    /// <param name="keepLastSaves">How many earlier versions to keep.</param>
    /// <param name="utcNow">Gives the current UTC time.</param>
    internal BackupStore(string folder, BackupMode mode, int keepLastSaves, Func<DateTime> utcNow)
        : this(folder, mode, keepLastSaves)
    {
        this.utcNow = utcNow;
    }

    /// <summary>
    /// Backs up the current content of a subtitle just before it is changed: always the original on the first save,
    /// and (in <see cref="BackupMode.OriginalPlusLastN"/>) the previous version on later saves.
    /// </summary>
    /// <param name="itemId">The library item id (hex, as in Jellyfin's item ids).</param>
    /// <param name="streamIndex">The subtitle stream index.</param>
    /// <param name="subtitlePath">The subtitle file's path; part of the identity, so a different file never inherits another's original.</param>
    /// <param name="currentContent">The exact bytes about to be replaced.</param>
    /// <returns>The backup files created (empty when nothing needed backing up).</returns>
    /// <exception cref="SubtitleWriteException">The backup could not be written. The save must not go ahead.</exception>
    public IReadOnlyList<string> BeforeSave(string itemId, int streamIndex, string subtitlePath, byte[] currentContent)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);
        ArgumentNullException.ThrowIfNull(currentContent);
        string key = Key(itemId, streamIndex, subtitlePath);
        string extension = Extension(subtitlePath);
        try
        {
            Directory.CreateDirectory(folder);
            var created = new List<string>();
            if (!Directory.EnumerateFiles(folder, key + "_*_" + OriginalKind + extension).Any())
            {
                created.Add(WriteNew(key, OriginalKind, extension, currentContent));
            }
            else if (mode == BackupMode.OriginalPlusLastN)
            {
                created.Add(WriteNew(key, SaveKind, extension, currentContent));
                Prune(key, SaveKind, extension, keepLastSaves);
            }

            return created;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw NotWritable(ex);
        }
        catch (IOException ex)
        {
            throw IoFailure(ex);
        }
    }

    /// <summary>
    /// Keeps a restore point: the content of a subtitle at the start of an editing session, whatever the backup mode.
    /// Only the newest three restore points of a subtitle are kept.
    /// </summary>
    /// <param name="itemId">The library item id (hex, as in Jellyfin's item ids).</param>
    /// <param name="streamIndex">The subtitle stream index.</param>
    /// <param name="subtitlePath">The subtitle file's path.</param>
    /// <param name="content">The exact bytes to keep.</param>
    /// <returns>The restore point file.</returns>
    /// <exception cref="SubtitleWriteException">The restore point could not be written. The save must not go ahead.</exception>
    public string KeepRestorePoint(string itemId, int streamIndex, string subtitlePath, byte[] content)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);
        ArgumentNullException.ThrowIfNull(content);
        string key = Key(itemId, streamIndex, subtitlePath);
        try
        {
            Directory.CreateDirectory(folder);
            string extension = Extension(subtitlePath);
            string path = WriteNew(key, RestorePointKind, extension, content);
            Prune(key, RestorePointKind, extension, RestorePointsKept);
            return path;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw NotWritable(ex);
        }
        catch (IOException ex)
        {
            throw IoFailure(ex);
        }
    }

    /// <summary>
    /// Keeps a subtitle file that is about to be replaced by an extracted copy of an embedded track. Never pruned.
    /// </summary>
    /// <param name="itemId">The library item id (hex, as in Jellyfin's item ids).</param>
    /// <param name="streamIndex">The file's own subtitle stream index, or -1 when it is not in the library.</param>
    /// <param name="subtitlePath">The file's path.</param>
    /// <param name="content">The exact bytes about to be replaced.</param>
    /// <returns>The backup file.</returns>
    /// <exception cref="SubtitleWriteException">The backup could not be written. The file must not be replaced.</exception>
    public string KeepReplaced(string itemId, int streamIndex, string subtitlePath, byte[] content) =>
        KeepForever(itemId, streamIndex, subtitlePath, content, ReplacedKind);

    /// <summary>
    /// Keeps an extracted subtitle file that is about to be deleted. Never pruned.
    /// </summary>
    /// <param name="itemId">The library item id (hex, as in Jellyfin's item ids).</param>
    /// <param name="streamIndex">The file's own subtitle stream index, or -1 when it is not in the library.</param>
    /// <param name="subtitlePath">The file's path.</param>
    /// <param name="content">The exact bytes about to be deleted.</param>
    /// <returns>The backup file.</returns>
    /// <exception cref="SubtitleWriteException">The backup could not be written. The file must not be deleted.</exception>
    public string KeepDeleted(string itemId, int streamIndex, string subtitlePath, byte[] content) =>
        KeepForever(itemId, streamIndex, subtitlePath, content, DeletedKind);

    /// <summary>
    /// Finds a kept version of a subtitle (an original, an earlier save or a restore point) by the SHA-256 of its
    /// content, newest first.
    /// </summary>
    /// <param name="itemId">The library item id (hex, as in Jellyfin's item ids).</param>
    /// <param name="streamIndex">The subtitle stream index.</param>
    /// <param name="subtitlePath">The subtitle file's path.</param>
    /// <param name="hash">SHA-256 (hex) of the wanted content.</param>
    /// <returns>The content, or null when no kept version has that hash.</returns>
    public byte[]? FindByHash(string itemId, int streamIndex, string subtitlePath, string hash)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);
        ArgumentNullException.ThrowIfNull(hash);
        string key = Key(itemId, streamIndex, subtitlePath);
        if (!Directory.Exists(folder))
        {
            return null;
        }

        string wanted = hash.Trim().ToLowerInvariant();
        IEnumerable<string> files = Directory.EnumerateFiles(folder, key + "_*" + Extension(subtitlePath))
            .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal);
        foreach (string file in files)
        {
            byte[] content = File.ReadAllBytes(file);
            if (string.Equals(SubtitleHash.Compute(content), wanted, StringComparison.Ordinal))
            {
                return content;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the first 8 hex digits of the SHA-256 of a subtitle file's full path, the part of a backup's name that
    /// ties it to that file.
    /// </summary>
    /// <param name="subtitlePath">The subtitle file's path.</param>
    /// <returns>8 lower-case hex digits.</returns>
    public static string PathIdOf(string subtitlePath)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);
        return PathId(subtitlePath);
    }

    /// <summary>
    /// Reads a backup file's name. Only names this store writes are accepted, so a name that passes is a plain file
    /// name in the backup folder and never a path.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <param name="size">The file's size, for <see cref="BackupEntry.Size"/>.</param>
    /// <returns>The entry, or null when the name is not a backup name.</returns>
    public static BackupEntry? Parse(string? fileName, long size = 0)
    {
        if (fileName is null)
        {
            return null;
        }

        Match m = BackupName().Match(fileName);
        if (!m.Success
            || !int.TryParse(m.Groups["stream"].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int stream)
            || !DateTime.TryParseExact(m.Groups["time"].Value, "yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime created))
        {
            return null;
        }

        BackupKind kind = m.Groups["kind"].Value switch
        {
            OriginalKind => BackupKind.Original,
            SaveKind => BackupKind.Save,
            RestorePointKind => BackupKind.RestorePoint,
            ReplacedKind => BackupKind.Replaced,
            _ => BackupKind.Deleted,
        };
        return new BackupEntry(fileName, m.Groups["item"].Value, stream, m.Groups["path"].Value, created, kind, m.Groups["ext"].Value, size);
    }

    /// <summary>
    /// Lists every backup in the folder, newest first. Files whose names this store did not write are left out.
    /// </summary>
    /// <returns>The backups.</returns>
    public IReadOnlyList<BackupEntry> List()
    {
        if (!Directory.Exists(folder))
        {
            return Array.Empty<BackupEntry>();
        }

        var list = new List<BackupEntry>();
        foreach (FileInfo file in new DirectoryInfo(folder).EnumerateFiles())
        {
            BackupEntry? entry = Parse(file.Name, file.Length);
            if (entry is not null)
            {
                list.Add(entry);
            }
        }

        return list.OrderByDescending(e => e.CreatedUtc).ThenByDescending(e => e.FileName, StringComparer.Ordinal).ToList();
    }

    /// <summary>
    /// Finds one backup by its file name.
    /// </summary>
    /// <param name="fileName">The backup's file name, as <see cref="List"/> gives it.</param>
    /// <returns>The entry, or null when there is no such backup.</returns>
    public BackupEntry? Find(string fileName)
    {
        if (Parse(fileName) is null)
        {
            return null;
        }

        var file = new FileInfo(Path.Combine(folder, fileName));
        return file.Exists ? Parse(fileName, file.Length) : null;
    }

    /// <summary>
    /// Reads a backup's content.
    /// </summary>
    /// <param name="fileName">The backup's file name, as <see cref="List"/> gives it.</param>
    /// <returns>The content, or null when there is no such backup.</returns>
    public byte[]? Read(string fileName)
    {
        if (Parse(fileName) is null)
        {
            return null;
        }

        try
        {
            return File.ReadAllBytes(Path.Combine(folder, fileName));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    /// <summary>
    /// Deletes one backup.
    /// </summary>
    /// <param name="fileName">The backup's file name, as <see cref="List"/> gives it.</param>
    /// <returns>False when there was no such backup.</returns>
    public bool Delete(string fileName)
    {
        if (Parse(fileName) is null)
        {
            return false;
        }

        string path = Path.Combine(folder, fileName);
        if (!File.Exists(path))
        {
            return false;
        }

        File.Delete(path);
        return true;
    }

    /// <summary>
    /// Removes backups made before a given age. Earlier versions and restore points always qualify; originals and the
    /// copies of replaced or deleted files only with <paramref name="includeKeptForever"/>.
    /// </summary>
    /// <param name="maxAge">Backups older than this are removed.</param>
    /// <param name="includeKeptForever">Whether originals, replaced and deleted files are removed too.</param>
    /// <returns>What was removed.</returns>
    public BackupCleanupResult RemoveOlderThan(TimeSpan maxAge, bool includeKeptForever)
    {
        DateTime cutoff = utcNow() - maxAge;
        int removed = 0;
        int failed = 0;
        long bytes = 0;
        foreach (BackupEntry entry in List())
        {
            if (entry.CreatedUtc >= cutoff || (entry.IsKeptForever && !includeKeptForever))
            {
                continue;
            }

            try
            {
                File.Delete(Path.Combine(folder, entry.FileName));
                removed++;
                bytes += entry.Size;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failed++;
            }
        }

        return new BackupCleanupResult(removed, bytes, failed);
    }

    private string KeepForever(string itemId, int streamIndex, string subtitlePath, byte[] content, string kind)
    {
        ArgumentNullException.ThrowIfNull(subtitlePath);
        ArgumentNullException.ThrowIfNull(content);
        string key = Key(itemId, streamIndex, subtitlePath);
        try
        {
            Directory.CreateDirectory(folder);
            return WriteNew(key, kind, Extension(subtitlePath), content);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw NotWritable(ex);
        }
        catch (IOException ex)
        {
            throw IoFailure(ex);
        }
    }

    [GeneratedRegex("^[0-9a-fA-F-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeId();

    [GeneratedRegex(@"^(?<item>[0-9a-f-]{1,64})_(?<stream>-?[0-9]{1,9})_(?<path>[0-9a-f]{8})_(?<time>[0-9]{8}T[0-9]{9}Z)(?:~[0-9]{2})?_(?<kind>original|save|restore|replaced|deleted)(?<ext>\.[a-z0-9]{1,10})$", RegexOptions.CultureInvariant)]
    private static partial Regex BackupName();

    private static string Key(string itemId, int streamIndex, string subtitlePath)
    {
        if (!SafeId().IsMatch(itemId))
        {
            throw new ArgumentException("The item id must be hexadecimal.", nameof(itemId));
        }

        return string.Create(CultureInfo.InvariantCulture, $"{itemId.ToLowerInvariant()}_{streamIndex}_{PathId(subtitlePath)}");
    }

    private static string PathId(string path)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path)));
        return Convert.ToHexStringLower(hash)[..8];
    }

    // The subtitle's own extension, lower case, so a backup opens as the format it is.
    private static string Extension(string subtitlePath)
    {
        string extension = Path.GetExtension(subtitlePath).ToLowerInvariant();
        return string.IsNullOrEmpty(extension) ? ".srt" : extension;
    }

    private string WriteNew(string key, string kind, string extension, byte[] content)
    {
        string prefix = key + "_";
        string stamp = utcNow().ToString("yyyyMMdd'T'HHmmssfff'Z'", CultureInfo.InvariantCulture);

        // The new name must sort after every kept one of its kind, since pruning keeps the last names in order: not
        // only after a backup made earlier in the same millisecond, but also after one whose name pruning freed, and
        // after one stamped later by a clock that has since gone back.
        string? newest = Directory.EnumerateFiles(folder, prefix + "*_" + kind + extension)
            .Select(f => Path.GetFileName(f))
            .Max(StringComparer.Ordinal);
        if (newest is not null && string.CompareOrdinal(newest, prefix.Length, stamp, 0, stamp.Length) > 0)
        {
            stamp = newest.Substring(prefix.Length, stamp.Length);
        }

        for (int attempt = 0; ; attempt++)
        {
            if (attempt > 99)
            {
                throw new IOException("Too many backups of one subtitle in the same millisecond.");
            }

            // "~" sorts after "_", so a second backup in the same millisecond still sorts as the newer one.
            string suffix = attempt == 0 ? string.Empty : "~" + attempt.ToString("D2", CultureInfo.InvariantCulture);
            string name = prefix + stamp + suffix + "_" + kind + extension;
            if (newest is not null && string.CompareOrdinal(name, newest) <= 0)
            {
                continue;
            }

            string path = Path.Combine(folder, name);
            try
            {
                // CreateNew: an existing backup, original or not, is never overwritten.
                using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                stream.Write(content);
                durability.SyncFile(stream);
                return path;
            }
            catch (IOException) when (File.Exists(path) && attempt < 100)
            {
                // Same millisecond: try the next name.
            }
        }
    }

    private void Prune(string key, string kind, string extension, int keep)
    {
        List<string> kept = Directory.EnumerateFiles(folder, key + "_*_" + kind + extension)
            .OrderByDescending(f => Path.GetFileName(f), StringComparer.Ordinal)
            .ToList();
        foreach (string old in kept.Skip(keep))
        {
            File.Delete(old);
        }
    }

    private SubtitleWriteException NotWritable(UnauthorizedAccessException ex) => new(
        SubtitleWriteError.NotWritable,
        "The backup folder '" + folder + "' is not writable by the Jellyfin process (running as '" + Environment.UserName
            + "'). Nothing was saved.",
        innerException: ex);

    private SubtitleWriteException IoFailure(IOException ex) => new(
        SubtitleWriteError.Io,
        "Could not write a backup in '" + folder + "': " + ex.Message + " Nothing was saved.",
        innerException: ex);
}
