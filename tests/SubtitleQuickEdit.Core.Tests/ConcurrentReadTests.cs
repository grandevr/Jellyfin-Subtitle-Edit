using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SubtitleQuickEdit.Core.Editing;
using SubtitleQuickEdit.Core.Storage;
using SubtitleQuickEdit.Core.Subtitles;
using Xunit;

namespace SubtitleQuickEdit.Core.Tests;

/// <summary>
/// A read of a subtitle while one of our own in-place saves copies over it waits for the save, so it never sees the
/// file empty or cut short. Before, a save that raced such a copy got a 422 ("The file is empty") instead of a 409.
/// </summary>
public class ConcurrentReadTests
{
    private static readonly byte[] Old = Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nOld line one\n\n2\n00:00:03,000 --> 00:00:04,000\nOld line two\n");
    private static readonly byte[] New = Encoding.UTF8.GetBytes("1\n00:00:01,000 --> 00:00:02,000\nNew line one, a little longer\n\n2\n00:00:03,000 --> 00:00:04,000\nNew line two\n");

    [Fact]
    public async Task Inspect_during_an_in_place_copy_waits_and_sees_the_whole_new_file()
    {
        using var dir = new TempDir();
        string path = dir.Write("movie.en.srt", Old);
        var observer = new InspectMidCopy(path);

        WriteOutcome outcome = new SafeFileWriter(new RefusingMetadata(), observer, copyChunkBytes: 8).Write(path, New, SubtitleHash.Compute(Old));

        Assert.Equal(WriteMethod.InPlaceCopy, outcome.Method);
        TrackInspection seen = await observer.Reader!;
        Assert.True(seen.Document is not null, seen.Reason);
        Assert.Equal(SubtitleHash.Compute(New), seen.Document!.Hash);
    }

    private sealed class InspectMidCopy(string path) : IWriteObserver
    {
        public Task<TrackInspection>? Reader { get; private set; }

        public void OnStage(WriteStage stage)
        {
            if (stage == WriteStage.InPlaceChunkWritten && Reader is null)
            {
                Reader = Task.Run(() => SubtitleTrackInspector.Inspect(path));
                Thread.Sleep(300); // without the lock the reader runs now, with the file cut short
            }
        }
    }
}
