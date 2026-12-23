namespace SubtitleQuickEdit.Core.Storage;

/// <summary>
/// What a removal of old backups did.
/// </summary>
/// <param name="Removed">How many backups were removed.</param>
/// <param name="Bytes">Their total size in bytes.</param>
/// <param name="Failed">How many could not be removed (left in place).</param>
public sealed record BackupCleanupResult(int Removed, long Bytes, int Failed);
