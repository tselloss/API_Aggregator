using System.Net;
using ApiAggregator.Core.Abstractions;
using ApiAggregator.Infrastructure.Http;
using ApiAggregator.Tests.TestSupport;
using FakeItEasy;
using Microsoft.Extensions.Time.Testing;

namespace ApiAggregator.Tests.Infrastructure;

public class StatisticsHandlerTests
{
    private readonly FakeTimeProvider _time = new();
    private readonly IRequestStatisticsRecorder _recorder = A.Fake<IRequestStatisticsRecorder>();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Records_how_long_a_successful_call_took()
    {
        // Arrange
        using var client = CreateClient(_ =>
        {
            _time.Advance(TimeSpan.FromMilliseconds(150));
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        });

        // Act
        await client.GetAsync(new Uri("https://api.example.com/"), Ct);

        // Assert
        A.CallTo(() => _recorder.Record("github", TimeSpan.FromMilliseconds(150), true)).MustHaveHappenedOnceExactly();
    }

    [Fact]
    public async Task Records_a_call_that_threw_and_lets_the_exception_through()
    {
        // Arrange
        using var client = CreateClient(_ =>
        {
            _time.Advance(TimeSpan.FromSeconds(2));
            throw new HttpRequestException("Connection refused");
        });

        // Act
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync(new Uri("https://api.example.com/"), Ct));

        // Assert
        A.CallTo(() => _recorder.Record("github", TimeSpan.FromSeconds(2), false)).MustHaveHappenedOnceExactly();
    }

    private HttpClient CreateClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> network) =>
        new(new StatisticsHandler("github", _recorder, _time) { InnerHandler = new LambdaHttpMessageHandler(network) });
}
