using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.RavenDB.Expressions;
using Birko.Workflow.RavenDB.Models;
using FluentAssertions;
using Raven.Client.Documents;
using Xunit;

namespace Birko.Workflow.RavenDB.Tests;

/// <summary>
/// TASK-446, offline: the RQL the driver makes of the RavenDB workflow store's filter predicates, rendered from a
/// <c>DocumentStore</c> pointed at a dead port (TASK-218: query building is local) through the same
/// <see cref="RavenFilterRewriter"/> the store applies. It pins the TRANSLATION: a driver or rewriter change that dropped
/// or widened a conjunct (§ Conventions records RavenDB emitting no <c>where</c>) fails here with no server.
/// </summary>
/// <remarks>
/// <para>
/// This does not read the store's own predicate; the store builds its query inside a session that needs a server.
/// The chain that covers the store offline is two links: <c>WorkflowInstanceOwnershipTests</c>' source scan fails unless
/// each store's source holds exactly the predicate text used below, and this file fails unless that text renders with
/// both conjuncts. The live contract (<see cref="RavenWorkflowInstanceStoreContractTests"/>) asserts the rows and the
/// <c>UpdatedAt</c> order, which the store applies through its own ordering path and is not rendered here.
/// </para>
/// </remarks>
public sealed class RavenWorkflowInstanceQueryRenderingTests : IDisposable
{
    private readonly IDocumentStore _store =
        new DocumentStore { Urls = new[] { "http://127.0.0.1:65001" }, Database = "spec" }.Initialize();

    public void Dispose() => _store.Dispose();

    private string Rql(Expression<Func<RavenWorkflowInstanceModel, bool>> filter)
    {
        using var session = _store.OpenSession();
        return session.Query<RavenWorkflowInstanceModel>().Where(RavenFilterRewriter.Rewrite(filter)!).ToString()!;
    }

    [Fact]
    public void The_FindByState_predicate_renders_both_conjuncts()
    {
        const string workflowName = "OrderApproval", state = "Submitted";
        Rql(m => m.WorkflowName == workflowName && m.CurrentState == state)
            .Should().Be("from 'RavenWorkflowInstanceModels' where WorkflowName = $p0 and CurrentState = $p1");
    }

    [Fact]
    public void The_FindByStatus_predicate_renders_both_conjuncts()
    {
        const string workflowName = "OrderApproval";
        const int statusInt = 1;
        Rql(m => m.WorkflowName == workflowName && m.Status == statusInt)
            .Should().Be("from 'RavenWorkflowInstanceModels' where WorkflowName = $p0 and Status = $p1");
    }

    [Fact]
    public void The_FindByWorkflowName_predicate_renders_its_one_conjunct()
    {
        const string workflowName = "OrderApproval";
        Rql(m => m.WorkflowName == workflowName)
            .Should().Be("from 'RavenWorkflowInstanceModels' where WorkflowName = $p0");
    }
}
