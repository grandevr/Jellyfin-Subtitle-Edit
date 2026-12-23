using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleQuickEdit.Api.Models;

/// <summary>
/// The body of a request to restore a backup from the settings page.
/// </summary>
public class RestoreBackupBody
{
    /// <summary>
    /// Gets or sets the hash of the subtitle file as the backup list showed it (<c>currentHash</c>).
    /// </summary>
    [JsonPropertyName("baseHash")]
    public string? BaseHash { get; set; }
}
