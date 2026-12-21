using System.Reflection;
using FinTech.BuildingBlocks.Application.Behaviors;
using FinTech.BuildingBlocks.Application.Messaging;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinTech.BuildingBlocks.Application;

public static class DependencyInjection
{
    /// <summary>
    /// Registers the dispatcher, the pipeline behaviors, and every handler and validator
    /// found in <paramref name="assemblies"/>.
    /// </summary>
    public static IServiceCollection AddCqrs(this IServiceCollection services, params Assembly[] assemblies)
    {
        services.TryAddScoped<IDispatcher, Dispatcher>();

        // Order matters: logging is outermost, so validation failures are logged too.
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>)));
        services.TryAddEnumerable(ServiceDescriptor.Scoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>)));

        services.AddValidatorsFromAssemblies(assemblies, includeInternalTypes: true);

        foreach (var type in assemblies.SelectMany(assembly => assembly.GetTypes()))
        {
            if (type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false })
            {
                AddHandler(services, type);
            }
        }

        return services;
    }

    private static void AddHandler(IServiceCollection services, Type type)
    {
        var handlerInterfaces = type.GetInterfaces()
            .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IRequestHandler<,>));

        foreach (var handlerInterface in handlerInterfaces)
        {
            var existing = services.FirstOrDefault(service => service.ServiceType == handlerInterface);

            if (existing is null)
            {
                services.AddScoped(handlerInterface, type);
            }
            else if (existing.ImplementationType != type)
            {
                // Fail at startup instead of silently picking one of them at runtime.
                throw new InvalidOperationException(
                    $"{handlerInterface.GetGenericArguments()[0].Name} has more than one handler: " +
                    $"{existing.ImplementationType?.Name} and {type.Name}.");
            }
        }
    }
}
