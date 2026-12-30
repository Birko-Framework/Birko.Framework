using System;
using System.Linq.Expressions;
using Birko.Data.ElasticSearch.Tests.TestResources.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.ElasticSearch.Tests
{
    /// <summary>
    /// TASK-189, SH-L143: a cancellation raised while a filter's closure value is evaluated propagates as cancellation. It was
    /// wrapped in a NotSupportedException saying the filter shape is unsupported.
    /// </summary>
    public class Task189CancellationPropagatesTests
    {
        private sealed class Source
        {
            public string Value => throw new OperationCanceledException();
        }

        [Fact]
        public void Cancellation_during_evaluation_is_not_reported_as_an_unsupported_filter()
        {
            var source = new Source();
            Expression<Func<DateModel, bool>> filter = x => x.Text == source.Value;

            var act = () => Birko.Data.ElasticSearch.ElasticSearch.ParseFilterQuery(filter);

            act.Should().Throw<OperationCanceledException>();
        }

        [Fact]
        public void An_untranslatable_filter_is_still_reported_as_unsupported()
        {
            Expression<Func<DateModel, bool>> filter = x => x.Text.GetHashCode() == 3;
            var act = () => Birko.Data.ElasticSearch.ElasticSearch.ParseFilterQuery(filter);
            act.Should().Throw<NotSupportedException>();
        }
    }
}
