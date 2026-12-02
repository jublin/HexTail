namespace HexTail.Domain;

/// <summary>
/// The rows of a rebuilt stream: the merged lines (already capped to the stream buffer's size), the
/// merger that produced them (holding the watermark state that later incremental merges continue from),
/// and each search's matching row indices in <see cref="Lines"/>.
/// </summary>
public sealed record StreamRebuildResult(
    StreamMerger Merger,
    IReadOnlyList<Line> Lines,
    IReadOnlyDictionary<Search, List<int>> SearchResults
);

/// <summary>
/// Re-merges a stream from snapshots of its members' lines. Pure: it touches only the merger and line
/// arrays it is given and reads the searches' immutable queries, so it can run off the UI thread while
/// the member buffers keep changing.
/// </summary>
public static class StreamRebuild
{
    /// <param name="merger">A fresh merger for the stream's member ids. It is returned in the result.</param>
    /// <param name="members">Each member's id and a snapshot of its lines, in arrival order.</param>
    /// <param name="maxLines">The stream buffer's cap: only the newest lines are kept.</param>
    /// <param name="searches">The stream buffer's searches, scanned against the kept lines.</param>
    public static StreamRebuildResult Run(
        StreamMerger merger,
        IReadOnlyList<(string Id, IReadOnlyList<Line> Lines)> members,
        int maxLines,
        IReadOnlyList<Search> searches
    )
    {
        ArgumentNullException.ThrowIfNull(merger);
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(searches);
        foreach (var (id, lines) in members)
            merger.Add(id, lines);
        var merged = merger.FlushAll();

        var skip = Math.Max(0, merged.Count - maxLines);
        var kept = new Line[merged.Count - skip];
        for (var i = 0; i < kept.Length; i++)
            kept[i] = merged[skip + i];

        var results = new Dictionary<Search, List<int>>(
            searches.Count,
            ReferenceEqualityComparer.Instance
        );
        foreach (var search in searches)
        {
            var matches = new List<int>();
            for (var i = 0; i < kept.Length; i++)
                if (search.Query.IsMatch(kept[i].Raw))
                    matches.Add(i);
            results[search] = matches;
        }
        return new StreamRebuildResult(merger, kept, results);
    }
}
