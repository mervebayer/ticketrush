using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TicketRush.Infrastructure.Persistence;
using TicketRush.Application.Events;
using TicketRush.Application.Abstractions;
using TicketRush.Infrastructure.Persistence.Repositories;
using TicketRush.Infrastructure.Persistence.Queries;
using TicketRush.Application.Holds;

namespace TicketRush.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Connection string 'Default' not found.");

        services.AddDbContext<TicketRushDbContext>(options =>
            options.UseSqlServer(connectionString));

        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IHoldRepository, HoldRepository>();
        services.AddScoped<IEventQueries, EventQueries>();
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<TicketRushDbContext>());
        return services;
    }
}