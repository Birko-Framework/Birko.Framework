using System;
using Birko.Data.Migrations.RavenDB.Context;
using Birko.Data.Patterns.Schema;
using FluentAssertions;
using Raven.Client.Documents;
using Xunit;

namespace Birko.Data.Migrations.RavenDB.Tests;

/// <summary>TASK-299: an index declared on a field descriptor is refused by this collection builder, naming CreateIndex, never accepted and dropped.</summary>
public class Task299InlineIndexRefusalTests
{
    [Fact]
    public void An_inline_index_is_refused()
    {
        var field = new FieldDescriptor { Name = "Code", Type = FieldType.String };
        field.Indexes.Add(new FieldIndex("ix_code", 0, false, false));
        var collection = new RavenDBSchemaBuilder(new DocumentStore { Urls = new[] { "http://localhost:8080" }, Database = "probe" }).CreateCollection("Rows");

        var act = () => collection.WithField(field);

        act.Should().Throw<NotSupportedException>().Which.Message.Should().Contain("ix_code").And.Contain("CreateIndex");
    }

    [Fact]
    public void A_field_without_an_index_is_still_accepted()
    {
        var collection = new RavenDBSchemaBuilder(new DocumentStore { Urls = new[] { "http://localhost:8080" }, Database = "probe" }).CreateCollection("Rows");
        var act = () => collection.WithField(new FieldDescriptor { Name = "Code", Type = FieldType.String });
        act.Should().NotThrow();
    }
}
