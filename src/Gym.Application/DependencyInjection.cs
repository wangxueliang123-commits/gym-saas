using System.Reflection;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Common;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        services.AddTransient(typeof(MediatR.IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddSingleton<ICheckinNotifier, NullCheckinNotifier>();
        return services;
    }
}
