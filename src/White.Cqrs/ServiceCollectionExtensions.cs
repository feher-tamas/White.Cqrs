using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace White.Cqrs;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWhiteCqrs(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        services.AddScoped<IDispatcher, Dispatcher>();

        var openInterfaces = new[]
        {
            typeof(ICommandHandler<>),
            typeof(ICommandHandler<,>),
            typeof(IQueryHandler<,>),
            typeof(IDomainEventHandler<>)
        };

        foreach (var assembly in assemblies)
        {
            var types = assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition);

            foreach (var type in types)
            {
                var implementedInterfaces = type.GetInterfaces()
                    .Where(i => i.IsGenericType && openInterfaces.Contains(i.GetGenericTypeDefinition()));

                foreach (var implementedInterface in implementedInterfaces)
                {
                    services.AddScoped(implementedInterface, type);
                }
            }
        }

        return services;
    }
}
