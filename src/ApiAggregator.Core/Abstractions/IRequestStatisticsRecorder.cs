namespace ApiAggregator.Core.Abstractions;

public interface IRequestStatisticsRecorder
{
    void Record(string source, TimeSpan duration, bool succeeded);
}
