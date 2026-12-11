namespace TicketRush.IntegrationTests;

/// <summary>
/// All API test classes share one factory (one test database cleanup)
/// and never run in parallel with each other.
/// </summary>
[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<TicketRushApiFactory>
{
    public const string Name = "Api";
}
