using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SubtitleQuickEdit.Core.Subtitles;

/// <summary>
/// Builds a file's new content from its original bytes and a set of patches, so every byte outside the patches stays
/// as it was.
/// </summary>
internal static class ByteSplicer
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    /// <summary>
    /// Encodes text in the file's encoding, turning <c>\n</c> into the file's line ending first.
    /// </summary>
    /// <param name="encoding">The file's encoding.</param>
    /// <param name="text">The text, with <c>\n</c> breaks.</param>
    /// <param name="eol">The line ending to use, or null to leave breaks as they are.</param>
    /// <param name="cuePosition">The cue the text belongs to, for messages.</param>
    /// <returns>The bytes.</returns>
    /// <exception cref="SubtitleEditException">A character cannot be represented in the encoding.</exception>
    internal static byte[] Encode(SubtitleEncoding encoding, string text, string? eol, int? cuePosition)
    {
        string withBreaks = eol is null ? text : text.Replace("\n", eol, StringComparison.Ordinal);
        try
        {
            return encoding.Encoding.GetBytes(withBreaks);
        }
        catch (EncoderFallbackException ex)
        {
            string shown = ex.CharUnknownHigh != '\0'
                ? string.Create(CultureInfo.InvariantCulture, $"U+{char.ConvertToUtf32(ex.CharUnknownHigh, ex.CharUnknownLow):X4}")
                : string.Create(CultureInfo.InvariantCulture, $"'{ex.CharUnknown}' (U+{(int)ex.CharUnknown:X4})");
            throw new SubtitleEditException(
                SubtitleEditError.Unrepresentable,
                $"The character {shown} cannot be stored in this file's {encoding.Name} encoding.",
                cuePosition);
        }
    }

    /// <summary>
    /// Applies the patches, in offset order (then by <see cref="BytePatch.Order"/>), to the original bytes.
    /// </summary>
    /// <param name="original">The original bytes.</param>
    /// <param name="patches">The patches; none may overlap.</param>
    /// <returns>The new content.</returns>
    internal static byte[] Splice(ReadOnlySpan<byte> original, IEnumerable<BytePatch> patches)
    {
        List<BytePatch> ordered = patches.OrderBy(p => p.Offset).ThenBy(p => p.Order).ToList();
        using var output = new MemoryStream(original.Length + 256);
        int cursor = 0;
        foreach (BytePatch patch in ordered)
        {
            if (patch.Offset < cursor)
            {
                throw new SubtitleEditException(SubtitleEditError.VerificationFailed, "Internal error: overlapping edits.");
            }

            output.Write(original[cursor..patch.Offset]);
            output.Write(patch.Bytes);
            cursor = patch.Offset + patch.Length;
        }

        output.Write(original[cursor..]);
        return output.ToArray();
    }

    /// <summary>
    /// Keeps a UTF-8 file without a byte-order mark readable as UTF-8 after an edit. Such a file is read by guessing (here
    /// and in Jellyfin), and a few new characters, such as a typographic apostrophe in an otherwise plain-ASCII file, can
    /// make the guess a single-byte code page, so the player would show garbage. Then the edited file gets a UTF-8
    /// byte-order mark, which every reader honours; otherwise it stays as it is.
    /// </summary>
    /// <param name="original">The encoding of the file before the edit.</param>
    /// <param name="content">The edited content.</param>
    /// <returns>The content, with a byte-order mark in front when it needs one.</returns>
    internal static byte[] KeepUtf8(SubtitleEncoding original, byte[] content)
    {
        if (original.BomLength != 0 || !string.Equals(original.Name, "utf-8", StringComparison.Ordinal))
        {
            return content;
        }

        SubtitleEncoding? after = SubtitleEncoding.Detect(content);
        if (after is not null && string.Equals(after.Name, "utf-8", StringComparison.Ordinal))
        {
            return content;
        }

        return [.. Utf8Bom, .. content];
    }

    /// <summary>
    /// The encoding a verified edit must be read in: the original's, with a byte-order mark if <see cref="KeepUtf8"/>
    /// added one.
    /// </summary>
    /// <param name="original">The encoding of the file before the edit.</param>
    /// <param name="content">The edited content.</param>
    /// <returns>The byte-order-mark length the edited file must have.</returns>
    internal static int ExpectedBomLength(SubtitleEncoding original, ReadOnlySpan<byte> content) =>
        original.BomLength == 0 && string.Equals(original.Name, "utf-8", StringComparison.Ordinal) && content.StartsWith(Utf8Bom)
            ? Utf8Bom.Length
            : original.BomLength;

    /// <summary>
    /// Repeats a line ending 0, 1 or 2 times.
    /// </summary>
    /// <param name="value">The line ending.</param>
    /// <param name="count">How often.</param>
    /// <returns>The repeated text.</returns>
    internal static string Repeat(string value, int count)
    {
        if (count <= 0)
        {
            return string.Empty;
        }

        return count == 1 ? value : value + value;
    }
}
