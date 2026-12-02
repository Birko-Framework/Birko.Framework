using System;
using Birko.Data.SQL.Fields;
using FluentAssertions;
using Xunit;

namespace Birko.Data.SQL.Tests.DataBase
{
    /// <summary>
    /// TASK-1037 (the user's follow-up, 2026-12-02: "so we don't have any other issue there in future") — the Birko.Models
    /// bases <c>AbstractTree</c>, <c>AbstractPercentage</c> and <c>ValueData</c> are marked <c>[UtcTimestamps]</c>, so every
    /// model built on them, the SQL ones here included, maps its audit times as instants. Pure reflection, no database.
    /// </summary>
    public class Task1037UtcTimestampBaseTests
    {
        private sealed class Tree : Birko.Models.AbstractDatabaseTree { }
        private sealed class Percentage : Birko.Models.AbstractDatabasePercentage { }

        [Theory]
        [InlineData(typeof(Tree))]
        [InlineData(typeof(Percentage))]
        [InlineData(typeof(Birko.Models.DatabaseValueData))]
        [InlineData(typeof(Birko.Models.ValueData))]
        public void Models_on_the_birko_models_bases_map_their_audit_times_as_instants(Type model)
        {
            Load(model, "CreatedAt").Should().BeOfType<UtcDateTimeField>();
            Load(model, "UpdatedAt").Should().BeOfType<UtcDateTimeField>();
            Load(model, "PrevUpdatedAt").Should().BeOfType<NullableUtcDateTimeField>();
        }

        private static AbstractField Load(Type model, string property)
            => Assert.Single(Birko.Data.SQL.DataBase.LoadField(model.GetProperty(property)!, model));
    }
}
