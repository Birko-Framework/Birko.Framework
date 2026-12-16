using Birko.Workflow.Core;
using Birko.Workflow.Execution;
using Birko.Workflow.Visualization;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddSingleton<IWorkflowEngine>(new WorkflowEngine());
        services.AddSingleton<IWorkflowDiagramGenerator, MermaidDiagramGenerator>();
        return services;
    }

    public static IServiceCollection AddWorkflowEngine(this IServiceCollection services, Action<WorkflowEngineOptions> configure)
    {
        var options = new WorkflowEngineOptions();
        configure(options);

        if (options.PublishStateChanges)
        {
            services.AddSingleton<IWorkflowEngine>(sp =>
            {
                // Each registered callback is its own subscriber, so the engine isolates them: one that throws neither stops
                // the others nor hides their failures (rulebook #25, TASK-172). They are resolved at each notification, as
                // before, so a callback that needs the engine itself is not a circular dependency.
                return new WorkflowEngine(() => sp.GetServices<Action<StateChangeRecord, string, Guid>>())
                {
                    LockWaitTimeout = options.LockWaitTimeout
                };
            });
        }
        else
        {
            services.AddSingleton<IWorkflowEngine>(new WorkflowEngine { LockWaitTimeout = options.LockWaitTimeout });
        }

        services.AddSingleton<IWorkflowDiagramGenerator, MermaidDiagramGenerator>();
        return services;
    }
}
