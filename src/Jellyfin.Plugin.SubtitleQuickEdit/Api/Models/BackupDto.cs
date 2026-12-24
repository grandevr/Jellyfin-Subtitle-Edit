using System;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleQuickEdit.Api.Models;

/// <summary>
/// One backup of a subtitle file, as the settings page lists it.
/// </summary>
public class BackupDto
{
    /// <summary>
    /// Gets or sets the backup's file name, which is its id in the Backups routes.
    /// </summary>
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets why it was kept: Original, Save, RestorePoint, Replaced or Deleted.
    /// </summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets when it was made.
    /// </summary>
    [JsonPropertyName("created")]
    public DateTimeOffset Created { get; set; }

    /// <summary>
    /// Gets or sets its size in bytes.
    /// </summary>
    [JsonPropertyName("size")]
    public long Size { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether it has the same content as the subtitle file now.
    /// </summary>
    [JsonPropertyName("sameAsCurrent")]
    public bool SameAsCurrent { get; set; }
}
