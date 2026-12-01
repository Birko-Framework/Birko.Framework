using System;
using System.Linq;
using System.Linq.Expressions;
using Birko.Data.CosmosDB.Stores;
using Birko.Workflow.CosmosDB.Models;
using FluentAssertions;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Cosmos.Linq;
using Xunit;

namespace Birko.Workflow.CosmosDB.Tests;

/// <summary>
/// TASK-446, offline: the SQL the driver makes of the Cosmos DB workflow store's filter predicates, rendered with no
/// account and no network (TASK-309: <c>ToQueryDefinition().QueryText</c> off a container built from an unreachable
/// endpoint), through the same <see cref="CosmosFilterRewrite"/> pre-pass the store applies. It pins the TRANSLATION: a
/// driver or rewriter change that dropped or widened a conjunct (§ Conventions records Cosmos's <c>root["x"] = null</c>)
/// fails here with no emulator.
/// </summary>
/// <remarks>
/// This does not read the store's own predicate; the store's query builder is private. The chain that covers the store
/// offline is two links: <c>WorkflowInstanceOwnershipTests</c>' source scan fails unless each store's source holds
/// exactly the predicate text used below, and this file fails unless that text renders with both conjuncts. The live
/// contract (<see cref="CosmosWorkflowInstanceStoreContractTests"/>) asserts the rows and the <c>UpdatedAt</c> order.
/// </remarks>
public sealed class CosmosWorkflowInstanceQueryRenderingTests
{
    private static readonly CosmosClient Client = new("AccountEndpoint=http://127.0.0.1:65002/;AccountKey=C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==");

    private static string Sql(Expression<Func<CosmosWorkflowInstanceModel, bool>> filter) =>
        Client.GetContainer("db", "c").GetItemLinqQueryable<CosmosWorkflowInstanceModel>()
            .Where(CosmosFilterRewrite.Prepare(filter)!)
            .ToQueryDefinition().QueryText;

    [Fact]
    public void FindByState_renders_both_conjuncts()
    {
        const string workflowName = "OrderApproval", state = "Submitted";
        var sql = Sql(m => m.WorkflowName == workflowName && m.CurrentState == state);
        sql.Should().Contain("[\"WorkflowName\"] = \"OrderApproval\"").And.Contain("[\"CurrentState\"] = \"Submitted\"").And.Contain(" AND ");
        sql.Should().NotContain(" OR ");
    }

    [Fact]
    public void FindByStatus_renders_both_conjuncts()
    {
        const string workflowName = "OrderApproval";
        const int statusInt = 1;
        var sql = Sql(m => m.WorkflowName == workflowName && m.Status == statusInt);
        sql.Should().Contain("[\"WorkflowName\"] = \"OrderApproval\"").And.Contain("[\"Status\"] = 1").And.Contain(" AND ");
        sql.Should().NotContain(" OR ");
    }

    [Fact]
    public void FindByWorkflowName_renders_its_one_conjunct()
    {
        const string workflowName = "OrderApproval";
        Sql(m => m.WorkflowName == workflowName).Should().Contain("WHERE (root[\"WorkflowName\"] = \"OrderApproval\")");
    }
}
