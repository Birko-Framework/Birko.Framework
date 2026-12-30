using Birko.Workflow.Core;
using Birko.Workflow.Execution;
using Birko.Workflow.Visualization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Birko.Workflow.Extensions;

public sealed class WorkflowEngineOptions
{
    public bool PublishStateChanges { get; set; }

    /// <summary>See <see cref="WorkflowEngine.LockWaitTimeout"/>: null (the default) waits as long as it takes.</summary>
    public TimeSpan? LockWaitTimeout
    {
        get => _lockWaitTimeout;
        set => _lockWaitTimeout = WorkflowEngine.ValidLockWaitTimeout(value);
    }

    private TimeSpan? _lockWaitTimeout;
}

public static class WorkflowServiceCollectionExtensions
{
    public static IServiceCollection AddWorkflowEngine(this IServiceCollection services)
    {
        // TASK-179, SH-L378: a later call replaces the earlier registration, so a library default followed by an app's
        // configured call leaves one engine, the app's. Each call added another, and IEnumerable<IWorkflowEngine> held both.
        services.Replace(ServiceDescriptor.Singleton<IWorkflowEngine>(new WorkflowEngine()));
        services.Replace(ServiceDescriptor.Singleton<IWorkflowDiagramGenerator, MermaidDiagramGenerator>());
        return services;
    }

    public static IServiceCollection AddWorkflowEngine(this IServiceCollection services, Action<WorkflowEngineOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure); // TASK-179, SH-L378
        var options = new WorkflowEngineOptions();
        configure(options);

        if (options.PublishStateChanges)
        {
            // TASK-179, SH-L379: subscribers are resolved from the root provider at each notification, so register them as
            // singletons or transients. A scoped one cannot be resolved there; that failure is recorded in
            // StateChangedSubscriberFailures, and the transition stands.
            services.Replace(ServiceDescriptor.Singleton<IWorkflowEngine>(sp =>
            {
                // Each registered callback is its own subscriber, so the engine isolates them: one that throws neither stops
                // the others nor hides their failures (rulebook #25, TASK-172). They are resolved at each notification, as
                // before, so a callback that needs the engine itself is not a circular dependency.
                return new WorkflowEngine(() => sp.GetServices<Action<StateChangeRecord, string, Guid>>())
                {
                    LockWaitTimeout = options.LockWaitTimeout
                };
            }));
        }
        else
        {
            services.Replace(ServiceDescriptor.Singleton<IWorkflowEngine>(new WorkflowEngine { LockWaitTimeout = options.LockWaitTimeout }));
        }

        services.Replace(ServiceDescriptor.Singleton<IWorkflowDiagramGenerator, MermaidDiagramGenerator>());
        return services;
    }
}
