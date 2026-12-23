namespace SubtitleQuickEdit.Core.Storage;

/// <summary>
/// Why a backup was kept.
/// </summary>
public enum BackupKind
{
    /// <summary>The content from before the very first save of a subtitle.</summary>
    Original,

    /// <summary>The content from before a later save ("Original + last N saves").</summary>
    Save,

    /// <summary>The content at the start of an editing session, or from before a restore.</summary>
    RestorePoint,

    /// <summary>A subtitle file that an extracted copy replaced.</summary>
    Replaced,

    /// <summary>A subtitle file made in the editor that an admin deleted.</summary>
    Deleted,
}
