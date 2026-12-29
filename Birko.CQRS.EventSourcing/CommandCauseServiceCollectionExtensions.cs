using Birko.CQRS.Pipeline;
using Microsoft.Extensions.DependencyInjection;

namespace Birko.CQRS.EventSourcing
{
    /// <summary>TASK-1087: registration of the command-cause pipeline step.</summary>
    public static class CommandCauseServiceCollectionExtensions
    {
        /// <summary>
        /// Every command sent through the mediator runs inside a cause named after it, so the events its handler's writes
        /// produce carry the command's name and its <see cref="RecordInCauseAttribute"/> properties (FEATURE-025 D8).
        /// </summary>
        public static IServiceCollection AddCommandCauses(this IServiceCollection services)
        {
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(CommandCauseBehavior<,>));
            return services;
        }
    }
}
