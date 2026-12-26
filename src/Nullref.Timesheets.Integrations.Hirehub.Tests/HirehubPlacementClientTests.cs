using System.Net;
using Nullref.Timesheets.Integrations.Hirehub.Services;

namespace Nullref.Timesheets.Integrations.Hirehub.Tests;

public class HirehubPlacementClientTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Seen { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen = request;
            return Task.FromResult(respond(request));
        }
    }

    private static (HirehubPlacementClient Client, StubHandler Handler) Build(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var handler = new StubHandler(respond);
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(x => x.CreateClient(HirehubPlacementClient.HttpClientName)).Returns(() => new HttpClient(handler, disposeHandler: false));
        var settings = new HirehubSettings { Enabled = true, BaseUrl = "https://hub.example.test/", ApiToken = "hh_secret " };
        return (new HirehubPlacementClient(factory.Object, settings), handler);
    }

    [Fact]
    public async Task GetChanges_SendsTheBearerTokenAndCursorAndReadsTheFeed()
    {
        // Arrange
        const string body = """
            {"items":[{"applicationExternalId":"app-1","candidateExternalId":"c-1","jobExternalId":"j-1","status":"Active",
              "startDate":"2026-11-02","endDate":"2027-01-29","extensionCount":1,"updatedAt":"2026-10-20T10:00:00Z"}],
             "page":1,"pageSize":100,"totalItems":1,"hasMore":false,"nextUpdatedSince":"2026-10-20T10:00:00Z"}
            """;
        var (client, handler) = Build(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });

        // Act
        var feed = await client.GetChanges(new DateTimeOffset(2026, 10, 18, 0, 0, 0, TimeSpan.Zero), 1);

        // Assert
        var placement = Assert.Single(feed.Items);
        Assert.Equal("app-1", placement.ApplicationExternalId);
        Assert.Equal(new DateOnly(2027, 1, 29), placement.EndDate);
        Assert.False(placement.IsCancelled);
        Assert.False(feed.HasMore);
        Assert.Equal("Bearer", handler.Seen!.Headers.Authorization!.Scheme);
        Assert.Equal("hh_secret", handler.Seen.Headers.Authorization.Parameter);
        Assert.StartsWith("https://hub.example.test/api/v1/assignments?updatedSince=2026-10-18T00%3A00%3A00.0000000Z&page=1&pageSize=100", handler.Seen.RequestUri!.ToString());
    }

    [Fact]
    public async Task GetChanges_ANon200_Throws()
    {
        // Arrange
        var (client, _) = Build(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        // Act and assert
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetChanges(DateTimeOffset.UtcNow, 1));
    }
}
