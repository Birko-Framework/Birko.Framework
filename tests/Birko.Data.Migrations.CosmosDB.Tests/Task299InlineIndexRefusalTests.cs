using System;
using Birko.Data.Migrations.CosmosDB.Context;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using Microsoft.Azure.Cosmos;
using Xunit;

namespace Birko.Data.Migrations.CosmosDB.Tests;

/// <summary>TASK-299: an index declared on a field descriptor is refused by this collection builder, naming CreateIndex, never accepted and dropped.</summary>
public class Task299InlineIndexRefusalTests
{
    private const string EmulatorKey = "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";

    [Fact]
    public void An_inline_index_is_refused()
    {
        var field = new FieldDescriptor { Name = "Code", Type = FieldType.String };
        field.Indexes.Add(new FieldIndex("ix_code", 0, false, false));
        var collection = new CosmosDBSchemaBuilder(new CosmosClient("https://localhost:8081/", EmulatorKey).GetDatabase("probe")).CreateCollection("Rows");

        var act = () => collection.WithField(field);

        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("ix_code").And.Contain("CreateIndex");
    }
}
