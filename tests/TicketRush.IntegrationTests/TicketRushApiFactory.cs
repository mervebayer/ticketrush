using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TicketRush.Api.BackgroundJobs;
using TicketRush.Infrastructure.Persistence;

namespace TicketRush.IntegrationTests;

public class TicketRushApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string LocalConnectionString =
        "Server=localhost;Database=TicketRush_Test;Trusted_Connection=True;TrustServerCertificate=True";

    // CI sets TICKETRUSH_TEST_DB; locally we fall back to Windows authentication.
    private static string ConnectionString =>
        Environment.GetEnvironmentVariable("TICKETRUSH_TEST_DB") ?? LocalConnectionString;

    // Tests cannot rely on the key `dotnet user-jwts` put in user secrets: it exists only on the
    // developer's machine, not in CI. So the API under test trusts this test-only key instead,
    // and tests sign real JWTs with it. The token still goes through the real JwtBearer pipeline
    // (signature, issuer, audience, lifetime, claim mapping).
    private const string TestIssuer = "ticketrush-tests";
    private const string TestAudience = "ticketrush-api-tests";
    private static readonly SymmetricSecurityKey TestSigningKey =
        new(Encoding.UTF8.GetBytes("ticketrush-integration-tests-signing-key-not-a-secret")); // HS256 needs >= 32 bytes

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);

        builder.ConfigureTestServices(services =>
        {
            // PostConfigure runs after the API's own configuration (appsettings + user secrets),
            // so these values replace whatever `dotnet user-jwts` wrote.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                TokenValidationParameters p = options.TokenValidationParameters;
                p.ValidIssuers = [TestIssuer];
                p.ValidAudiences = [TestAudience];
                p.IssuerSigningKeys = [TestSigningKey];
            });

            // The expiration job would run on a real timer inside the test host and could expire holds
            // in the middle of a test. Tests drive HoldExpirationService directly with a fixed clock instead.
            // Only our job is removed: the web server itself is an IHostedService too.
            ServiceDescriptor? job = services.SingleOrDefault(d => d.ImplementationType == typeof(HoldExpirationJob));
            if (job is not null)
                services.Remove(job);
        });
    }

    /// <summary>Creates a signed JWT for <paramref name="userId"/>, as an identity provider would.</summary>
    public static string CreateToken(string userId)
    {
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = TestIssuer,
            Audience = TestAudience,
            Subject = new ClaimsIdentity([new Claim(JwtRegisteredClaimNames.Sub, userId)]),
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(TestSigningKey, SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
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
