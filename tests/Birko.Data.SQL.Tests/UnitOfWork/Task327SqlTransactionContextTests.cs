using System;
using Birko.Data.SQL.Stores;
using Birko.Data.SQL.UnitOfWork;
using FluentAssertions;
using System.Data.Common;
using Moq;
using Xunit;

namespace Birko.Data.SQL.Tests.UnitOfWork;

/// <summary>
/// SH-L390 (TASK-327): <see cref="SqlTransactionContext"/> took its connection and transaction unguarded, so a null one
/// travelled through <c>SetTransactionContext</c> into every enlisted store and surfaced as a NullReferenceException at
/// the first command, far from the cause. It now refuses either at construction, naming the argument, like its siblings
/// (<c>SqlUnitOfWork</c>, <c>ElasticSearchUnitOfWork</c>).
/// </summary>
public class Task327SqlTransactionContextTests
{
    /// <summary>SH-L389: <see cref="SqlUnitOfWork"/> sat in the global namespace; it lives beside its siblings now
    /// (<c>Birko.Data.ElasticSearch.UnitOfWork</c>, <c>Birko.Data.MongoDB.UnitOfWork</c>).</summary>
    [Fact]
    public void SqlUnitOfWork_is_in_the_sql_unit_of_work_namespace()
    {
        typeof(SqlUnitOfWork).Namespace.Should().Be("Birko.Data.SQL.UnitOfWork");
    }

    [Fact]
    public void A_null_connection_is_refused_by_name()
    {
        var transaction = Mock.Of<DbTransaction>();

        FluentActions.Invoking(() => new SqlTransactionContext(null!, transaction))
            .Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("connection");
    }

    [Fact]
    public void A_null_transaction_is_refused_by_name()
    {
        var connection = Mock.Of<DbConnection>();

        FluentActions.Invoking(() => new SqlTransactionContext(connection, null!))
            .Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("transaction");
    }

    [Fact]
    public void A_valid_pair_is_held_as_given()
    {
        var connection = Mock.Of<DbConnection>();
        var transaction = Mock.Of<DbTransaction>();

        var context = new SqlTransactionContext(connection, transaction);

        context.Connection.Should().BeSameAs(connection);
        context.Transaction.Should().BeSameAs(transaction);
    }
}
