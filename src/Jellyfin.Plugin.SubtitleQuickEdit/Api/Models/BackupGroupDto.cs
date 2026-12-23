using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Jellyfin.Plugin.SubtitleQuickEdit.Api.Models;

/// <summary>
/// The backups of one subtitle file, newest first.
/// </summary>
public class BackupGroupDto
{
    /// <summary>
    /// Gets or sets a key that stays the same for this subtitle file: the item id, the path part and the extension.
    /// </summary>
    [JsonPropertyName("key")]
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the item id.
    /// </summary>
    [JsonPropertyName("itemId")]
    public string ItemId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the item's name, or null when the item is gone from the library.
    /// </summary>
    [JsonPropertyName("itemName")]
    public string? ItemName { get; set; }

    /// <summary>
    /// Gets or sets the subtitle file's name, or null when the item has no such subtitle file any more.
    /// </summary>
    [JsonPropertyName("fileName")]
    public string? FileName { get; set; }

    /// <summary>
    /// Gets or sets the subtitle's stream index now, or null.
    /// </summary>
    [JsonPropertyName("streamIndex")]
    public int? StreamIndex { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a backup can be restored onto the file.
    /// </summary>
    [JsonPropertyName("restorable")]
    public bool Restorable { get; set; }

    /// <summary>
    /// Gets or sets why the backups cannot be restored, when they cannot.
    /// </summary>
    [JsonPropertyName("note")]
    public string? Note { get; set; }

    /// <summary>
    /// Gets or sets the SHA-256 of the subtitle file now, to send as <c>baseHash</c> with a restore; null when it cannot be read.
    /// </summary>
    [JsonPropertyName("currentHash")]
    public string? CurrentHash { get; set; }

    /// <summary>
    /// Gets or sets the backups, newest first.
    /// </summary>
    [JsonPropertyName("backups")]
    public IReadOnlyList<BackupDto> Backups { get; set; } = Array.Empty<BackupDto>();
}
