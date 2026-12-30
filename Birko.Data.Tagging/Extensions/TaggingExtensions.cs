using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Birko.Data.Tagging;

public static class TaggingExtensions
{
    /// <summary>
    /// Registers the ITagService in the DI container, once: a second call keeps the first registration (TryAdd; TASK-186,
    /// SH-L100). The implementation's own dependencies (its Tag and EntityTag stores) must be registered too, in any order;
    /// registration order does not matter (SH-L101 removed the claim that it does).
    /// </summary>
    public static IServiceCollection AddTagService<TImpl>(this IServiceCollection services)
        where TImpl : class, ITagService
    {
        services.TryAddScoped<ITagService, TImpl>();
        return services;
    }
}
