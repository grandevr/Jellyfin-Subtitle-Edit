namespace SubtitleQuickEdit.Core.Editing;

/// <summary>
/// A request to put one subtitle file back to a backup chosen by its file name (from the settings page).
/// </summary>
/// <param name="ItemId">The library item id, used for the backup names.</param>
/// <param name="StreamIndex">The subtitle stream index now, used for the backup names.</param>
/// <param name="Path">The subtitle file, already resolved by the caller from the item's own streams.</param>
/// <param name="BaseHash">SHA-256 (hex) of the file as the admin last saw it.</param>
/// <param name="BackupFileName">The backup's file name. It must be a backup of this item and this file.</param>
public sealed record RestoreBackupRequest(
    string ItemId,
    int StreamIndex,
    string Path,
    string BaseHash,
    string BackupFileName);
