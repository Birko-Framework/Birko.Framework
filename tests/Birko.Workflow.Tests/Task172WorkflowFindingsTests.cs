using Birko.Workflow.Core;
using Birko.Workflow.Definition;
using Birko.Workflow.Execution;
using FluentAssertions;
using Xunit;

namespace Birko.Workflow.Tests;

/// <summary>TASK-172: the medium workflow-state-machine findings, each test naming the finding and its mechanism.</summary>
public class Task172WorkflowFindingsTests
{
    public sealed class Order
    {
        public int Amount { get; set; }
    }

    private static WorkflowDefinition<Order> Simple(
        Func<IWorkflowInstance<Order>, CancellationToken, Task>? transitionAction = null,
        Func<IWorkflowInstance<Order>, CancellationToken, Task>? entryAction = null)
    {
        var builder = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And();
        var review = builder.State("Review");
        if (entryAction != null) review.OnEntry(entryAction);
        var transition = review.And().Transition("submit", "Draft", "Review");
        if (transitionAction != null) transition.Action(transitionAction);
        return transition.And().Build();
    }

    /// <summary>SH-M413: a state-changed subscriber that throws does not fault a transition that completed.</summary>
    [Fact]
    public async Task A_throwing_subscriber_does_not_fault_a_completed_transition()
    {
        var engine = new WorkflowEngine((_, _, _) => throw new InvalidOperationException("subscriber"));
        var workflow = Simple();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.IsSuccess.Should().BeTrue();
        instance.CurrentState.Should().Be("Review");
        instance.Status.Should().Be(WorkflowStatus.Active);
        instance.History.Should().ContainSingle();
        engine.StateChangedSubscriberFailures.Should().ContainKey(typeof(InvalidOperationException).FullName!,
            "a swallowed subscriber failure is recorded (rulebook #25)");
    }

    /// <summary>SH-M413: each subscriber is called on its own, so one that throws does not stop the next.</summary>
    [Fact]
    public async Task A_throwing_subscriber_does_not_stop_the_next()
    {
        var heard = 0;
        Action<StateChangeRecord, string, Guid> subscribers = (_, _, _) => throw new InvalidOperationException("first");
        subscribers += (_, _, _) => heard++;
        var engine = new WorkflowEngine(subscribers);
        var workflow = Simple();

        await engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "submit");

        heard.Should().Be(1);
    }

    /// <summary>SH-M414 (the user's decision): a cancelled transition is undone, the instance stays Active and can fire
    /// again, and the cancellation propagates as itself.</summary>
    [Fact]
    public async Task A_cancelled_transition_rolls_back_and_stays_active()
    {
        using var cts = new CancellationTokenSource();
        var workflow = Simple(entryAction: (_, ct) =>
        {
            cts.Cancel();
            ct.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        });
        var engine = new WorkflowEngine();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var act = () => engine.FireAsync(workflow, instance, "submit", cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        instance.CurrentState.Should().Be("Draft");
        instance.Status.Should().Be(WorkflowStatus.Active);
        instance.History.Should().BeEmpty();
    }

    /// <summary>SH-M415: a WorkflowException raised by a user action is rolled back like any failure, instead of leaving
    /// the state advanced, the instance Active and no history.</summary>
    [Fact]
    public async Task A_workflow_exception_from_an_action_is_rolled_back()
    {
        var workflow = Simple(entryAction: (_, _) => throw new WorkflowCompletedException("Child", Guid.NewGuid()));
        var engine = new WorkflowEngine();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var act = () => engine.FireAsync(workflow, instance, "submit");

        (await act.Should().ThrowAsync<WorkflowActionException>()).WithInnerException<WorkflowCompletedException>();
        instance.CurrentState.Should().Be("Draft");
        instance.Status.Should().Be(WorkflowStatus.Faulted);
    }

    private static WorkflowDefinition<Order> FastOrSlow() =>
        new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Fast").And()
            .State("Slow").And()
            .Transition("submit", "Draft", "Fast").Guard(i => i.Data.Amount < 100, "small orders only").And()
            .Transition("submit", "Draft", "Slow").And()
            .Build();

    /// <summary>SH-M416 (the user's decision): the first transition whose guards pass fires, so an unguarded fallback
    /// declared after a guarded alternative is reachable.</summary>
    [Fact]
    public async Task A_guarded_alternative_falls_through_to_the_next_transition()
    {
        var engine = new WorkflowEngine();
        var workflow = FastOrSlow();
        var big = WorkflowInstance<Order>.Create(workflow, new Order { Amount = 500 });
        var small = WorkflowInstance<Order>.Create(workflow, new Order { Amount = 50 });

        (await engine.FireAsync(workflow, big, "submit")).ToState.Should().Be("Slow");
        (await engine.FireAsync(workflow, small, "submit")).ToState.Should().Be("Fast");
        engine.GetPermittedTriggers(workflow, WorkflowInstance<Order>.Create(workflow, new Order { Amount = 500 }))
            .Should().Contain("submit");
    }

    /// <summary>SH-M416: Denied only when every candidate denies, with every reason.</summary>
    [Fact]
    public async Task Denied_carries_every_candidates_reasons()
    {
        var workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("A").And()
            .State("B").And()
            .Transition("go", "Draft", "A").Guard(_ => false, "not A").And()
            .Transition("go", "Draft", "B").Guard(_ => false, "not B").And()
            .Build();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await new WorkflowEngine().FireAsync(workflow, instance, "go");

        result.IsDenied.Should().BeTrue();
        result.DenialReasons.Should().Equal("not A", "not B");
    }

    /// <summary>SH-M417: a state declared twice is refused at Build; the engine read only the first.</summary>
    [Fact]
    public void A_state_declared_twice_is_refused()
    {
        var builder = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Done").And()
            .State("Done").IsFinal().And()
            .Transition("finish", "Draft", "Done").And();

        builder.Invoking(b => b.Build()).Should().Throw<InvalidOperationException>().WithMessage("*Done*");
    }

    /// <summary>SH-M419 (the user's decision): two fires on one instance are serialized. The second evaluates against the
    /// state the first left, so it finds no transition instead of both firing from Draft.</summary>
    [Fact]
    public async Task Concurrent_fires_on_one_instance_are_serialized()
    {
        var release = new TaskCompletionSource();
        var started = new TaskCompletionSource();
        var workflow = Simple(transitionAction: async (_, _) =>
        {
            started.TrySetResult();
            await release.Task;
        });
        var engine = new WorkflowEngine();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var first = engine.FireAsync(workflow, instance, "submit");
        await started.Task;
        var second = engine.FireAsync(workflow, instance, "submit");
        await Task.Delay(50);
        second.IsCompleted.Should().BeFalse("the second fire waits for the first");
        release.SetResult();

        (await first).IsSuccess.Should().BeTrue();
        (await second).IsNotFound.Should().BeTrue("Review has no submit transition");
        instance.History.Should().ContainSingle();
    }

    /// <summary>Callbacks registered through AddWorkflowEngine are separate subscribers: one that throws does not stop the
    /// next, and its failure is recorded (rulebook #25).</summary>
    [Fact]
    public async Task Registered_callbacks_are_isolated_from_each_other()
    {
        var heard = 0;
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Action<StateChangeRecord, string, Guid>>(
            services, (_, _, _) => throw new InvalidOperationException("first"));
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Action<StateChangeRecord, string, Guid>>(
            services, (_, _, _) => heard++);
        Birko.Workflow.Extensions.WorkflowServiceCollectionExtensions.AddWorkflowEngine(services, o => o.PublishStateChanges = true);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var engine = (WorkflowEngine)Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IWorkflowEngine>(provider);
        var workflow = Simple();

        await engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "submit");

        heard.Should().Be(1);
        engine.StateChangedSubscriberFailures.Should().ContainKey(typeof(InvalidOperationException).FullName!);
    }

    private static WorkflowDefinition<Order> ThreeStep(Func<IWorkflowInstance<Order>, CancellationToken, Task>? approveAction = null)
    {
        var t = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And().State("Review").And().State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved");
        if (approveAction != null) t.Action(approveAction);
        return t.And().Build();
    }

    /// <summary>Registered callbacks are resolved when a transition happens, so one whose factory needs the engine is not
    /// a circular dependency.</summary>
    [Fact]
    public async Task A_registered_callback_may_depend_on_the_engine()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        var heard = 0;
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Action<StateChangeRecord, string, Guid>>(
            services, sp =>
            {
                Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IWorkflowEngine>(sp);
                return (_, _, _) => heard++;
            });
        Birko.Workflow.Extensions.WorkflowServiceCollectionExtensions.AddWorkflowEngine(services, o => o.PublishStateChanges = true);
        using var provider = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        var engine = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<IWorkflowEngine>(provider);
        var workflow = Simple();

        await engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "submit");

        heard.Should().Be(1);
    }

    /// <summary>A failure resolving the subscribers is recorded; it does not fail a transition that has happened.</summary>
    [Fact]
    public async Task A_failure_resolving_subscribers_does_not_fail_the_transition()
    {
        var engine = new WorkflowEngine(() => throw new InvalidOperationException("cannot resolve"));
        var workflow = Simple();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.IsSuccess.Should().BeTrue();
        engine.StateChangedSubscriberFailures.Should().ContainKey(typeof(InvalidOperationException).FullName!);
    }

    // ── Run-to-completion (TASK-172, the user's decision) ──

    /// <summary>An entry action that raises the next trigger advances the instance after its own transition completes:
    /// the history and the announcements read in the order the transitions happened, each announced once.</summary>
    [Fact]
    public async Task A_raised_trigger_runs_after_the_transition_that_raised_it()
    {
        var heard = new List<string>();
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) => heard.Add(record.ToState));
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry((inst, _) =>
            {
                engine.Raise(workflow!, inst, "approve");
                inst.CurrentState.Should().Be("Review", "a raised trigger does not run inside the transition");
                return Task.CompletedTask;
            }).And()
            .State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved").And()
            .Build();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.IsSuccess.Should().BeTrue();
        result.ToState.Should().Be("Review");
        result.FollowUps.Should().ContainSingle().Which.ToState.Should().Be("Approved");
        instance.CurrentState.Should().Be("Approved");
        instance.History.Select(h => h.ToState).Should().Equal("Review", "Approved");
        heard.Should().Equal(new[] { "Review", "Approved" }, "each transition is announced exactly once, in order");
    }

    /// <summary>A subscriber raises the next trigger the same way; it runs after the announced transition.</summary>
    [Fact]
    public async Task A_subscriber_raises_the_next_trigger()
    {
        var workflow = ThreeStep();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());
        var heard = 0;
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) =>
        {
            heard++;
            if (record.ToState == "Review") engine.Raise(workflow, instance, "approve");
        });

        var result = await engine.FireAsync(workflow, instance, "submit");

        instance.CurrentState.Should().Be("Approved");
        result.FollowUps.Should().ContainSingle().Which.IsSuccess.Should().BeTrue();
        heard.Should().Be(2, "each transition is announced exactly once");
    }

    /// <summary>A direct FireAsync on the instance from inside its own transition is refused at once, naming Raise,
    /// rather than interrupting the transition or waiting on it.</summary>
    [Fact]
    public async Task A_direct_fire_from_inside_the_transition_is_refused()
    {
        var engine = new WorkflowEngine();
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry((inst, ct) => engine.FireAsync(workflow!, inst, "approve", ct)).And()
            .State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved").And()
            .Build();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var fire = engine.FireAsync(workflow, instance, "submit");
        (await Task.WhenAny(fire, Task.Delay(5000))).Should().BeSameAs(fire, "refused, not deadlocked");

        (await fire.Invoking(async f => await f).Should().ThrowAsync<WorkflowActionException>())
            .WithInnerException<InvalidOperationException>().WithMessage("*Use Raise*");
    }

    /// <summary>Raise outside a running transition is refused: there is nothing to queue behind.</summary>
    [Fact]
    public void Raise_outside_a_transition_is_refused()
    {
        var workflow = ThreeStep();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        new WorkflowEngine().Invoking(e => e.Raise(workflow, instance, "submit"))
            .Should().Throw<InvalidOperationException>().WithMessage("*call FireAsync*");
    }

    /// <summary>The user's decision: a transition that fails discards what it raised.</summary>
    [Fact]
    public async Task A_failed_transition_discards_what_it_raised()
    {
        var engine = new WorkflowEngine();
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review")
                .OnEntry((inst, _) => { engine.Raise(workflow!, inst, "approve"); return Task.CompletedTask; })
                .OnEntry((_, _) => throw new InvalidOperationException("entry failed")).And()
            .State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved").And()
            .Build();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        await engine.Invoking(e => e.FireAsync(workflow, instance, "submit")).Should().ThrowAsync<WorkflowActionException>();

        instance.CurrentState.Should().Be("Draft");
        instance.History.Should().BeEmpty("the raised approve never ran");
    }

    /// <summary>The user's decision: a follow-up that fails is reported in FollowUps; the caller's own transition, which
    /// committed, is still its Success, and the instance is Faulted.</summary>
    [Fact]
    public async Task A_failed_follow_up_is_reported_not_thrown()
    {
        var workflow = ThreeStep((_, _) => throw new InvalidOperationException("approve failed"));
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) =>
        {
            if (record.ToState == "Review") engine.Raise(workflow, instance, "approve");
        });

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.IsSuccess.Should().BeTrue();
        var followUp = result.FollowUps.Should().ContainSingle().Subject;
        followUp.IsFailed.Should().BeTrue();
        followUp.Error.Should().BeOfType<WorkflowActionException>();
        instance.Status.Should().Be(WorkflowStatus.Faulted);
        instance.CurrentState.Should().Be("Review");
    }

    /// <summary>A trigger raised by a guard does not run when the caller's own trigger is denied: no transition happened.</summary>
    [Fact]
    public async Task A_trigger_raised_by_a_guard_does_not_run_when_denied()
    {
        var engine = new WorkflowEngine();
        WorkflowInstance<Order>? instance = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And().State("Review").And().State("Escalated").And()
            .Transition("submit", "Draft", "Review").Guard(_ => { engine.Raise(workflow!, instance!, "escalate"); return false; }, "no").And()
            .Transition("escalate", "Draft", "Escalated").And()
            .Build();
        instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.IsDenied.Should().BeTrue();
        result.FollowUps.Should().BeEmpty();
        instance.CurrentState.Should().Be("Draft");
    }

    /// <summary>Two branches of one action may raise at once; both run, in the order they were queued.</summary>
    [Fact]
    public async Task Parallel_branches_of_an_action_can_both_raise()
    {
        var engine = new WorkflowEngine();
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry(async (inst, _) =>
            {
                await Task.WhenAll(
                    Task.Run(() => engine.Raise(workflow!, inst, "a")),
                    Task.Run(() => engine.Raise(workflow!, inst, "b")));
            }).And()
            .State("A").And().State("B").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("a", "Review", "A").And()
            .Transition("b", "Review", "B").And()
            .Transition("a", "B", "A").And()
            .Transition("b", "A", "B").And()
            .Build();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.FollowUps.Should().HaveCount(2).And.OnlyContain(f => f.IsSuccess);
    }

    /// <summary>A cancellation during a follow-up is reported, its Error the OperationCanceledException; the follow-up is
    /// rolled back and the instance is not faulted, and the caller's committed transition stands.</summary>
    [Fact]
    public async Task A_cancelled_follow_up_is_reported_and_not_faulted()
    {
        using var cts = new CancellationTokenSource();
        var workflow = ThreeStep((_, ct) => { cts.Cancel(); ct.ThrowIfCancellationRequested(); return Task.CompletedTask; });
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) =>
        {
            if (record.ToState == "Review") engine.Raise(workflow, instance, "approve");
        });

        var result = await engine.FireAsync(workflow, instance, "submit", cts.Token);

        result.IsSuccess.Should().BeTrue();
        result.FollowUps.Should().ContainSingle().Which.Error.Should().BeAssignableTo<OperationCanceledException>();
        instance.CurrentState.Should().Be("Review");
        instance.Status.Should().Be(WorkflowStatus.Active);
    }

    /// <summary>A Raise after the fire has ended (work an action left running) is refused, not accepted and lost.</summary>
    [Fact]
    public async Task A_raise_after_the_fire_ended_is_refused()
    {
        var engine = new WorkflowEngine();
        var release = new TaskCompletionSource();
        Task? late = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry((inst, _) =>
            {
                late = Task.Run(async () => { await release.Task; engine.Raise(workflow!, inst, "approve"); });
                return Task.CompletedTask;
            }).And()
            .State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved").And()
            .Build();

        await engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "submit");
        release.SetResult();

        await late!.Invoking(async t => await t).Should().ThrowAsync<InvalidOperationException>();
    }

    /// <summary>A FireAsync on the instance that a subscriber starts without awaiting is refused at the call, so the
    /// refusal is recorded as that subscriber's failure rather than lost in a Task nobody observes.</summary>
    [Fact]
    public async Task An_unawaited_fire_from_a_subscriber_is_refused_visibly()
    {
        var workflow = ThreeStep();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) =>
        {
            if (record.ToState == "Review") _ = engine.FireAsync(workflow, instance, "approve");
        });

        await engine.FireAsync(workflow, instance, "submit");

        instance.CurrentState.Should().Be("Review");
        engine.StateChangedSubscriberFailures.Should().ContainKey(typeof(InvalidOperationException).FullName!);
    }

    /// <summary>The optional lock-wait timeout turns the cross-instance deadlock — A's action awaits a fire of B while B's
    /// action awaits a fire of A — into a WorkflowLockTimeoutException instead of a hang.</summary>
    [Fact]
    public async Task The_lock_wait_timeout_turns_a_cross_instance_deadlock_into_an_error()
    {
        var engine = new WorkflowEngine { LockWaitTimeout = TimeSpan.FromMilliseconds(300) };
        var bothInside = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var inside = 0;
        WorkflowInstance<Order>? a = null, b = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry(async (inst, ct) =>
            {
                if (Interlocked.Increment(ref inside) == 2) bothInside.SetResult();
                await bothInside.Task;
                var other = ReferenceEquals(inst, a) ? b! : a!;
                await engine.FireAsync(workflow!, other, "approve", ct);
            }).And()
            .State("Approved").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("approve", "Review", "Approved").And()
            .Build();
        a = WorkflowInstance<Order>.Create(workflow, new Order());
        b = WorkflowInstance<Order>.Create(workflow, new Order());

        var fireA = engine.FireAsync(workflow, a, "submit");
        var fireB = engine.FireAsync(workflow, b, "submit");
        var fires = Task.WhenAll(fireA, fireB);
        (await Task.WhenAny(fires, Task.Delay(10000))).Should().BeSameAs(fires, "the timeout ends the deadlock");

        // Both waits time out at about the same moment. Whichever times out first releases its instance, and the other
        // fire may then take that lock instead of timing out, failing for another reason (the other instance is no longer
        // where its action expected). So the guarantee is that the deadlock ends with at least one lock timeout, not that
        // the first task's is one: asserting on fires' first exception failed once on CI (ea882572) and never in 40 local runs.
        var inner = new[] { fireA, fireB }
            .Where(f => f.IsFaulted)
            .Select(f => f.Exception!.InnerException)
            .ToList();
        inner.Should().NotBeEmpty("a deadlock that ends ends with a failure");
        inner.Should().AllBeOfType<WorkflowActionException>();
        inner.Select(e => e!.InnerException).Should().Contain(e => e is WorkflowLockTimeoutException);
    }

    /// <summary>Without a timeout (the default) a fire waits for its turn as long as it takes, as before.</summary>
    [Fact]
    public void The_lock_wait_timeout_is_off_by_default()
    {
        new WorkflowEngine().LockWaitTimeout.Should().BeNull();
        new Birko.Workflow.Extensions.WorkflowEngineOptions().LockWaitTimeout.Should().BeNull();
    }

    /// <summary>A follow-up that is denied drops what its guards raised, as the caller's own denied trigger does.</summary>
    [Fact]
    public async Task A_denied_follow_up_drops_what_its_guards_raised()
    {
        var engine = new WorkflowEngine();
        WorkflowInstance<Order>? instance = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("Review").OnEntry((inst, _) => { engine.Raise(workflow!, inst, "x"); return Task.CompletedTask; }).And()
            .State("X").And().State("Y").And()
            .Transition("submit", "Draft", "Review").And()
            .Transition("x", "Review", "X").Guard(_ => { engine.Raise(workflow!, instance!, "y"); return false; }, "no x").And()
            .Transition("y", "Review", "Y").And()
            .Build();
        instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.FollowUps.Should().ContainSingle().Which.IsDenied.Should().BeTrue();
        instance.CurrentState.Should().Be("Review", "y was raised by a transition that did not happen");
    }

    /// <summary>A follow-up does not start after the caller's token is cancelled, even one with no action to notice it.</summary>
    [Fact]
    public async Task No_follow_up_starts_after_cancellation()
    {
        using var cts = new CancellationTokenSource();
        var workflow = ThreeStep();
        var instance = WorkflowInstance<Order>.Create(workflow, new Order());
        WorkflowEngine engine = null!;
        engine = new WorkflowEngine((record, _, _) =>
        {
            if (record.ToState != "Review") return;
            engine.Raise(workflow, instance, "approve");
            cts.Cancel();
        });

        var result = await engine.FireAsync(workflow, instance, "submit", cts.Token);

        instance.CurrentState.Should().Be("Review");
        result.FollowUps.Should().ContainSingle().Which.Error.Should().BeAssignableTo<OperationCanceledException>();
    }

    /// <summary>A null instance is an argument error in the returned Task, as before; only the run-to-completion refusal
    /// is thrown at the call.</summary>
    [Fact]
    public async Task An_argument_error_arrives_in_the_task()
    {
        Task<TransitionResult>? task = null;
        Exception? atCall = null;
        try { task = new WorkflowEngine().FireAsync(ThreeStep(), null!, "submit"); } catch (Exception e) { atCall = e; }

        atCall.Should().BeNull();
        await task!.Invoking(async t => await t).Should().ThrowAsync<ArgumentException>();
    }

    /// <summary>A lock-wait timeout the lock would refuse on every fire is refused when it is set.</summary>
    [Fact]
    public void An_invalid_lock_wait_timeout_is_refused_when_set()
    {
        FluentActions.Invoking(() => new WorkflowEngine { LockWaitTimeout = TimeSpan.FromSeconds(-5) })
            .Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => new Birko.Workflow.Extensions.WorkflowEngineOptions { LockWaitTimeout = TimeSpan.Zero })
            .Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>A raise cycle stops at MaxFollowUps with a failed follow-up, instead of holding the instance forever.</summary>
    [Fact]
    public async Task A_raise_cycle_stops_at_the_follow_up_cap()
    {
        var engine = new WorkflowEngine { MaxFollowUps = 5 };
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And()
            .State("X").OnEntry((inst, _) => { engine.Raise(workflow!, inst, "tick"); return Task.CompletedTask; }).And()
            .Transition("go", "Draft", "X").And()
            .Transition("tick", "X", "X").And()
            .Build();

        var fire = engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "go");
        (await Task.WhenAny(fire, Task.Delay(5000))).Should().BeSameAs(fire);

        var result = await fire;
        result.FollowUps.Should().HaveCount(6);
        result.FollowUps[^1].Error!.Message.Should().Contain("probably a cycle");
    }

    /// <summary>A guarded alternative that is denied takes its guard's raises with it, even when a later alternative fires.</summary>
    [Fact]
    public async Task A_denied_alternatives_raise_does_not_run_when_a_later_one_fires()
    {
        var engine = new WorkflowEngine();
        WorkflowInstance<Order>? instance = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And().State("Fast").And().State("Slow").And().State("Notified").And()
            .Transition("submit", "Draft", "Fast").Guard(_ => { engine.Raise(workflow!, instance!, "notify"); return false; }, "no").And()
            .Transition("submit", "Draft", "Slow").And()
            .Transition("notify", "Slow", "Notified").And()
            .Build();
        instance = WorkflowInstance<Order>.Create(workflow, new Order());

        var result = await engine.FireAsync(workflow, instance, "submit");

        result.ToState.Should().Be("Slow");
        result.FollowUps.Should().BeEmpty();
        instance.CurrentState.Should().Be("Slow");
    }

    /// <summary>GetPermittedTriggers is a query: a guard that raises neither throws there nor queues a follow-up.</summary>
    [Fact]
    public void GetPermittedTriggers_ignores_a_guards_raise()
    {
        var engine = new WorkflowEngine();
        WorkflowInstance<Order>? instance = null;
        WorkflowDefinition<Order>? workflow = null;
        workflow = new WorkflowBuilder<Order>("Orders")
            .InitialState("Draft")
            .State("Draft").And().State("Review").And()
            .Transition("submit", "Draft", "Review").Guard(_ => { engine.Raise(workflow!, instance!, "audit"); return true; }, "x").And()
            .Build();
        instance = WorkflowInstance<Order>.Create(workflow, new Order());

        engine.Invoking(e => e.GetPermittedTriggers(workflow, instance)).Should().NotThrow()
            .Which.Should().Contain("submit");
    }

    /// <summary>Subscriber failures are readable through the interface a container hands out.</summary>
    [Fact]
    public async Task Subscriber_failures_are_readable_through_the_interface()
    {
        IWorkflowEngine engine = new WorkflowEngine((_, _, _) => throw new InvalidOperationException("bus down"));
        var workflow = Simple();

        await engine.FireAsync(workflow, WorkflowInstance<Order>.Create(workflow, new Order()), "submit");

        engine.StateChangedSubscriberFailures.Should().ContainKey(typeof(InvalidOperationException).FullName!);
    }
}
