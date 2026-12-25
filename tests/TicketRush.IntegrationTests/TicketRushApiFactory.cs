using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketRush.Infrastructure.Persistence;

namespace TicketRush.IntegrationTests;

public class TicketRushApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string LocalConnectionString =
        "Server=localhost;Database=TicketRush_Test;Trusted_Connection=True;TrustServerCertificate=True";

    // CI sets TICKETRUSH_TEST_DB; locally we fall back to Windows authentication.
    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("TICKETRUSH_TEST_DB") ?? LocalConnectionString;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
    }

    public async Task InitializeAsync()
    {
        using IServiceScope scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TicketRushDbContext>();
        await db.Database.MigrateAsync();
        await db.Holds.ExecuteDeleteAsync();   // HoldSeats DB'de cascade ile gider; Seats→HoldSeats Restrict olduğu için önce bu
        await db.Seats.ExecuteDeleteAsync();
        await db.Events.ExecuteDeleteAsync();
    }

    Task IAsyncLifetime.DisposeAsync() => Task.CompletedTask;

}
