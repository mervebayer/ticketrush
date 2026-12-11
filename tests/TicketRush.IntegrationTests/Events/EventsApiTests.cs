using System.Net;
using System.Net.Http.Json;
using TicketRush.Api.Contracts.Events;

namespace TicketRush.IntegrationTests.Events;

[Collection(ApiCollection.Name)]
public class EventsApiTests
{
    private readonly HttpClient _client;

    public EventsApiTests(TicketRushApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task CreateEvent_ThenGetById_ReturnsSameEvent()
    {
        // Arrange
        var request = new CreateEventRequest(
            "Integration Test Concert",
            DateTimeOffset.UtcNow.AddDays(30),
            "Test Arena");

        // Act 1: create
        HttpResponseMessage createResponse = await _client.PostAsJsonAsync("/api/events", request);

        // Assert 1: 201 + Location header
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.NotNull(createResponse.Headers.Location);

        // Act 2: follow the Location header
        HttpResponseMessage getResponse = await _client.GetAsync(createResponse.Headers.Location);

        // Assert 2: 200 + same data
        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        EventResponse? body = await getResponse.Content.ReadFromJsonAsync<EventResponse>();
        Assert.NotNull(body);
        Assert.Equal(request.Name, body.Name);
        Assert.Equal(request.Location, body.Location);
        Assert.Equal(request.StartAt, body.StartAt);
    }

    [Fact]
    public async Task CreateEvent_WithPastStartAt_Returns400ProblemDetails()
    {
        // Arrange
        var request = new CreateEventRequest(
            "Past Concert",
            DateTimeOffset.UtcNow.AddDays(-1),
            "Test Arena");

        // Act
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/events", request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task GetEvent_WhenNotFound_Returns404()
    {
        // Act
        HttpResponseMessage response = await _client.GetAsync("/api/events/999999999");

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
