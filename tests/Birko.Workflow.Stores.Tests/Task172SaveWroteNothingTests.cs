using Birko.Configuration;
using Birko.Data.InMemory.Stores;
using Birko.Data.Models;
using Birko.Data.Stores;
using Birko.Workflow.Definition;
using Birko.Workflow.Execution;
using Birko.Workflow.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Workflow.Stores.Tests;

/// <summary>TASK-172, SH-M421: a store that writes nothing (one with no connection answers Guid.Empty) does not make
/// SaveAsync report success.</summary>
public class Task172SaveWroteNothingTests
{
    private sealed class WritesNothing<T> : AsyncInMemoryStore<T> where T : AbstractModel
    {
        protected override Task<Guid> CreateCoreAsync(T data, StoreDataDelegate<T>? processDelegate = null, CancellationToken ct = default)
            => Task.FromResult(Guid.Empty);
    }

    private sealed class Factory : IStoreFactory
    {
        public string Backend => "Test";
        public ISettings Settings => new Birko.Configuration.Settings("mem", "db");
        public IAsyncBulkStore<T> GetAsyncStore<T>() where T : AbstractModel => new WritesNothing<T>();
    }

    [Fact]
    public async Task A_save_that_wrote_nothing_throws()
    {
        var workflow = new WorkflowBuilder<string>("W").InitialState("A").State("A").And().State("B").And()
            .Transition("go", "A", "B").And().Build();
        var store = new FactoryWorkflowInstanceStore<string>(new Factory());

        var act = () => store.SaveAsync("W", WorkflowInstance<string>.Create(workflow, "x"));

        await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*wrote nothing*");
    }
}
