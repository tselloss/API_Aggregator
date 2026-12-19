using ApiAggregator.Core.Scoring;

namespace ApiAggregator.Tests.Core.Scoring;

public class RankScoreTests
{
    [Theory]
    [InlineData(0, 4, 1.0)]
    [InlineData(1, 4, 0.75)]
    [InlineData(3, 4, 0.25)]
    [InlineData(0, 1, 1.0)]
    public void From_gives_the_first_item_one_and_lowers_the_score_by_position(int index, int count, double expected)
    {
        // Act & Assert
        Assert.Equal(expected, RankScore.From(index, count), precision: 10);
    }
}
