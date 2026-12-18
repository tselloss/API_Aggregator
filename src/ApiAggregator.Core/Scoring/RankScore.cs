namespace ApiAggregator.Core.Scoring;

/// <summary>
/// Relevance based on the position in a source's own results (first = 1, last = 1/count).
/// Stars, points etc. can't be compared between APIs, but every search API already returns
/// its results ordered by relevance.
/// </summary>
public static class RankScore
{
    public static double From(int index, int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, count);

        return (double)(count - index) / count;
    }
}
