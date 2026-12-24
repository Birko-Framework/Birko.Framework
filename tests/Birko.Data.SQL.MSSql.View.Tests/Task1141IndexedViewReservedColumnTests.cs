using System;
using System.Threading.Tasks;
using Birko.Data.SQL.Attributes;
using Birko.Data.SQL.Connectors;
using Birko.Data.SQL.MSSql.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.MSSql.View.Tests;

[View(typeof(SbCustomerModel), typeof(SbOrderModel), nameof(SbCustomerModel.Guid), nameof(SbOrderModel.CustomerId), connect: ViewConnect.CheckExisting)]
public class T1141ReservedColumnView
{
    [ViewField(typeof(SbCustomerModel), nameof(SbCustomerModel.Guid))]
    public Guid? CustomerId { get; set; }

    /// <summary>A view column named like a SQL Server reserved word, emitted bare in the view's DDL.</summary>
    [ViewField(typeof(SbCustomerModel), nameof(SbCustomerModel.Name))]
    public string Key { get; set; } = null!;
}

/// <summary>
/// TASK-1141: <c>CreateIndexedView</c> refuses a view column named like a reserved word by name, as <c>CreateView</c> does
/// (TASK-872, <c>RequireUsableViewColumnNames</c>), before anything is sent. It built its SCHEMABINDING body through the
/// shared builder directly, skipping the check, so SQL Server's own syntax error came back instead. The refusal needs no
/// server: the connector points at <c>BIRKO_MSSQL_HOST</c> when set (so the old code reaches the server and fails there),
/// otherwise at an address nothing listens on.
/// </summary>
public class Task1141IndexedViewReservedColumnTests
{
    private static MSSqlConnector Connector() => new(new MSSqlSettings(
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_HOST") ?? "127.0.0.1", "master",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_USER") ?? "sa",
        Environment.GetEnvironmentVariable("BIRKO_MSSQL_PASSWORD") ?? "Birko!Passw0rd",
        int.TryParse(Environment.GetEnvironmentVariable("BIRKO_MSSQL_PORT"), out var p) ? p : 1)
    { TrustServerCertificate = true, ConnectionTimeout = 3 });

    [Fact]
    public void CreateIndexedView_refuses_a_reserved_column_name_by_name()
        => Connector().Invoking(c => c.CreateIndexedView(typeof(T1141ReservedColumnView), "t1141_view"))
            .Should().Throw<NotSupportedException>().WithMessage("*\"Key\"*reserved word*");

    [Fact]
    public async Task CreateIndexedViewAsync_refuses_a_reserved_column_name_by_name()
        => await Connector().Invoking(c => c.CreateIndexedViewAsync(typeof(T1141ReservedColumnView), "t1141_view"))
            .Should().ThrowAsync<NotSupportedException>().WithMessage("*\"Key\"*reserved word*");
}
