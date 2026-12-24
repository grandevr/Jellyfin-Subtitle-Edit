using System;
using System.Text;
using SubtitleQuickEdit.Core.Ass;
using SubtitleQuickEdit.Core.Srt;
using SubtitleQuickEdit.Core.Subtitles;
using SubtitleQuickEdit.Core.Vtt;
using Xunit;

namespace SubtitleQuickEdit.Core.Tests;

/// <summary>
/// A plain-ASCII file without a byte-order mark is read as UTF-8. A few new non-ASCII characters (a phone keyboard's
/// typographic apostrophe, an accented letter) can make the encoding guess a single-byte code page, so such an edit
/// gets a UTF-8 byte-order mark instead of being refused.
/// </summary>
public class PlainAsciiUtf8Tests
{
    private static readonly byte[] Bom = [0xEF, 0xBB, 0xBF];

    public static TheoryData<int, string> Cases() => new()
    {
        { 3, "It\u2019s fine." },
        { 30, "It\u2019s fine." },
        { 300, "It\u2019s fine." },
        { 30, "Caf\u00e9" },
        { 300, "Caf\u00e9" },
        { 300, "\u266a la la \u266a" },
        { 300, "Hyv\u00e4\u00e4 y\u00f6t\u00e4" },
    };

    private static string AsciiSrt(int count)
    {
        var sb = new StringBuilder();
        for (int i = 1; i <= count; i++)
        {
            sb.Append(i).Append("\r\n")
                .Append(SrtDocument.FormatTime(i * 3000)).Append(" --> ").Append(SrtDocument.FormatTime((i * 3000) + 2000)).Append("\r\n")
                .Append("I think we should go to the store, said man number ").Append(i).Append(".\r\n\r\n");
        }

        return sb.ToString();
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Srt_text_edit_with_non_ascii_saves_and_reads_back_as_utf8(int count, string text)
    {
        byte[] data = Encoding.ASCII.GetBytes(AsciiSrt(count));
        SrtDocument doc = SrtDocument.Parse(data).Document!;

        SubtitleApplyResult result = doc.Apply([new SubtitleTextEdit(1, doc.Cues[0].Text, text)]);

        byte[] content = result.Content.ToArray();
        SrtDocument after = SrtDocument.Parse(content).Document!;
        Assert.Equal("utf-8", after.Encoding.Name);
        Assert.Equal(text, after.Cues[0].Text);
        Assert.Equal(SubtitleHash.Compute(content), result.Hash);
        if (content.AsSpan().StartsWith(Bom))
        {
            // Everything after the mark is the plain splice.
            Assert.Equal(3, after.Encoding.BomLength);
        }
    }

    [Fact]
    public void Srt_added_line_with_a_typographic_apostrophe_saves()
    {
        byte[] data = Encoding.ASCII.GetBytes(AsciiSrt(20));
        SrtDocument doc = SrtDocument.Parse(data).Document!;

        SubtitleApplyResult result = doc.Apply([new SubtitleAddCue("n1", 100_000, 101_000, "Don\u2019t.")]);

        SrtDocument after = SrtDocument.Parse(result.Content.ToArray()).Document!;
        Assert.Equal("Don\u2019t.", after.Cues[^1].Text);
    }

    [Fact]
    public void Ascii_only_edit_of_an_ascii_file_gets_no_byte_order_mark()
    {
        byte[] data = Encoding.ASCII.GetBytes(AsciiSrt(20));
        SrtDocument doc = SrtDocument.Parse(data).Document!;

        SubtitleApplyResult result = doc.Apply([new SubtitleTextEdit(2, doc.Cues[1].Text, "Plain words.")]);

        Assert.False(result.Content.Span.StartsWith(Bom));
    }

    [Fact]
    public void Vtt_text_edit_with_a_typographic_apostrophe_saves()
    {
        var sb = new StringBuilder("WEBVTT\n\n");
        for (int i = 1; i <= 30; i++)
        {
            sb.Append(VttDocument.FormatTime(i * 3000)).Append(" --> ").Append(VttDocument.FormatTime((i * 3000) + 2000)).Append('\n')
                .Append("Line number ").Append(i).Append(" of the plain file.\n\n");
        }

        VttDocument doc = VttDocument.Parse(Encoding.ASCII.GetBytes(sb.ToString())).Document!;

        SubtitleApplyResult result = doc.Apply([new SubtitleTextEdit(1, doc.Cues[0].Text, "It\u2019s fine.")]);

        VttDocument after = VttDocument.Parse(result.Content.ToArray()).Document!;
        Assert.Equal("It\u2019s fine.", after.Cues[0].Text);
        Assert.Equal("utf-8", after.Encoding.Name);
    }

    [Fact]
    public void Ass_text_edit_with_a_typographic_apostrophe_saves()
    {
        var sb = new StringBuilder("[Script Info]\nScriptType: v4.00+\n\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n");
        for (int i = 1; i <= 30; i++)
        {
            sb.Append("Dialogue: 0,0:00:").Append((i * 2).ToString("D2", System.Globalization.CultureInfo.InvariantCulture))
                .Append(".00,0:00:").Append(((i * 2) + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture))
                .Append(".00,Default,,0,0,0,,Line number ").Append(i).Append(" of the plain file.\n");
        }

        AssDocument doc = AssDocument.Parse(Encoding.ASCII.GetBytes(sb.ToString())).Document!;

        SubtitleApplyResult result = doc.Apply([new SubtitleTextEdit(1, doc.Cues[0].Text, "It\u2019s fine.")]);

        AssDocument after = AssDocument.Parse(result.Content.ToArray()).Document!;
        Assert.Equal("It\u2019s fine.", after.Cues[0].Text);
        Assert.Equal("utf-8", after.Encoding.Name);
    }

    [Fact]
    public void A_line_that_already_ends_after_the_runtime_may_get_a_new_start()
    {
        byte[] data = Encoding.ASCII.GetBytes(AsciiSrt(3)); // last line: 00:00:09,000 --> 00:00:11,000
        SrtDocument doc = SrtDocument.Parse(data).Document!;
        SubtitleCue last = doc.Cues[2];

        SubtitleApplyResult result = doc.Apply([new SubtitleTextEdit(3, last.Text, last.Text) { NewStartMs = 8_500, NewEndMs = 11_000 }], runtimeMs: 10_000);
        Assert.Equal(8_500, SrtDocument.Parse(result.Content.ToArray()).Document!.Cues[2].StartMs);

        var ex = Assert.Throws<SubtitleEditException>(() =>
            doc.Apply([new SubtitleTextEdit(3, last.Text, last.Text) { NewStartMs = 8_500, NewEndMs = 11_500 }], runtimeMs: 10_000));
        Assert.Equal(SubtitleEditError.InvalidEdit, ex.Error);
    }
}
