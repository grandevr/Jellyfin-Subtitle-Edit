using System;

namespace SubtitleQuickEdit.Core.Storage;

/// <summary>
/// One file in the backup folder, as read from its name.
/// </summary>
/// <param name="FileName">The file's name (no folder).</param>
/// <param name="ItemId">The library item id, lower-case hex.</param>
/// <param name="StreamIndex">The subtitle stream index when the backup was made (indexes can shift later).</param>
/// <param name="PathId">The first 8 hex digits of the SHA-256 of the subtitle file's full path; see <see cref="BackupStore.PathIdOf"/>.</param>
/// <param name="CreatedUtc">When the backup was made, from its name.</param>
/// <param name="Kind">Why it was kept.</param>
/// <param name="Extension">The subtitle's extension, lower case, with the dot.</param>
/// <param name="Size">The file's size in bytes.</param>
public sealed record BackupEntry(
    string FileName,
    string ItemId,
    int StreamIndex,
    string PathId,
    DateTime CreatedUtc,
    BackupKind Kind,
    string Extension,
    long Size)
{
    /// <summary>
    /// Gets a value indicating whether automatic removal leaves this backup alone unless it is told to include
    /// originals: originals and copies of files that are gone from the media folder.
    /// </summary>
    public bool IsKeptForever => Kind is BackupKind.Original or BackupKind.Replaced or BackupKind.Deleted;
}
