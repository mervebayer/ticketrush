using Microsoft.Extensions.DependencyInjection;
using TicketRush.Application.Events;

namespace TicketRush.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton(TimeProvider.System);

        services.AddScoped<EventService>();

        return services;
    }
}
