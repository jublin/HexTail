using HexTail.Domain;

namespace HexTail.Tests.Domain;

public class StreamRebuildTests
{
    private static readonly DateTimeOffset Epoch = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static Line L(string raw, double seconds) =>
        new(raw) { Timestamp = Epoch.AddSeconds(seconds) };

    private static StreamMerger Merger(params string[] ids) =>
        new(ids, StreamMerger.DefaultHold, () => Epoch.AddHours(1));

    [Fact]
    public void Run_MergesMembersByTimestamp_AndLeavesNothingPending()
    {
        var merger = Merger("a", "b");

        var result = StreamRebuild.Run(
            merger,
            [("a", [L("a1", 1), L("a3", 3)]), ("b", [L("b2", 2), L("b4", 4)])],
            maxLines: 100,
            searches: []
        );

        Assert.Same(merger, result.Merger);
        Assert.Equal(["a1", "b2", "a3", "b4"], result.Lines.Select(l => l.Raw));
        Assert.Empty(merger.Release());
        Assert.Equal(Epoch.AddSeconds(4), merger.LastReleased);
    }

    [Fact]
    public void Run_KeepsOnlyTheNewestMaxLines_AndIndexesSearchesAgainstTheKeptLines()
    {
        var stream = new FileBuffer(maxLines: 3);
        var odd = new Search(new CompiledQuery("odd", MatchMode.Literal, false), "#f00", stream);

        var result = StreamRebuild.Run(
            Merger("a", "b"),
            [
                ("a", [L("a1 odd", 1), L("a3 odd", 3), L("a5 odd", 5)]),
                ("b", [L("b2", 2), L("b4", 4)]),
            ],
            maxLines: 3,
            searches: [odd]
        );

        Assert.Equal(["a3 odd", "b4", "a5 odd"], result.Lines.Select(l => l.Raw));
        Assert.Equal([0, 2], result.SearchResults[odd]);
    }
}
