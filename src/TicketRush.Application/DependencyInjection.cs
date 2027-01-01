using Microsoft.Extensions.DependencyInjection;
using TicketRush.Application.Events;
using TicketRush.Application.Holds;

namespace TicketRush.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<EventService>();
        services.AddScoped<HoldService>();
        services.AddScoped<HoldExpirationService>();
        return services;
    }
}
