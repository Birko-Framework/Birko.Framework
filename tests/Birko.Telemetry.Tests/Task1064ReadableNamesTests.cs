using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Linq;
using System.Threading.Tasks;
using Birko.Data.InMemory.Stores;
using Birko.Data.Stores;
using FluentAssertions;
using Xunit;

namespace Birko.Telemetry.Tests;

/// <summary>
/// TASK-1064, for DraCode's TASK-124. DraCode wraps a factory store through its interface
/// (<c>WithAsyncBulkInstrumentation&lt;IAsyncBulkStore&lt;T&gt;, T&gt;</c>), and the span was named after
/// <c>typeof(TStore).FullName</c>: "Birko.Data.Stores.IAsyncBulkStore`1[[DraCode...Entity, DraCode.KoboldLair,
/// Version=1.0.0.0, Culture=neutral, PublicKeyToken=null]].Read", in the Aspire dashboard and in every metric series. The
/// span is now "{Entity}.{Operation}" and the store type the inner store's runtime type, short and readable.
/// </summary>
[Collection(StoreMeterCollection.Name)]
public sealed class Task1064ReadableNamesTests : IDisposable
{
    public sealed class Task1064Row : Data.Models.AbstractModel { public string Name { get; set; } = ""; }

    private readonly ConcurrentQueue<Activity> _spans = new();
    private readonly ConcurrentQueue<Dictionary<string, object?>> _metricTags = new();
    private readonly ActivityListener _activities;
    private readonly MeterListener _meters;

    public Task1064ReadableNamesTests()
    {
        _activities = new ActivityListener
        {
            ShouldListenTo = s => s.Name == BirkoTelemetryConventions.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                if (a.GetTagItem(BirkoTelemetryConventions.EntityTypeTag)?.ToString()?.Contains(nameof(Task1064Row)) == true)
                    _spans.Enqueue(a);
            },
        };
        ActivitySource.AddActivityListener(_activities);

        _meters = new MeterListener
        {
            InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BirkoTelemetryConventions.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            },
        };
        _meters.SetMeasurementEventCallback<double>((_, _, tags, _) => Record(tags));
        _meters.SetMeasurementEventCallback<long>((_, _, tags, _) => Record(tags));
        _meters.Start();
    }

    private void Record(ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var tag in tags)
            dict[tag.Key] = tag.Value;
        if (dict.GetValueOrDefault(BirkoTelemetryConventions.EntityTypeTag)?.ToString()?.Contains(nameof(Task1064Row)) == true)
            _metricTags.Enqueue(dict);
    }

    public void Dispose()
    {
        _activities.Dispose();
        _meters.Dispose();
    }

    [Fact]
    public async Task A_store_wrapped_through_its_interface_names_its_span_and_tags_readably()
    {
        IAsyncBulkStore<Task1064Row> factoryStore = new AsyncInMemoryStore<Task1064Row>();
        var wrapper = factoryStore.WithAsyncBulkInstrumentation<IAsyncBulkStore<Task1064Row>, Task1064Row>();

        await wrapper.ReadAsync();

        var span = _spans.Should().ContainSingle().Subject;
        span.DisplayName.Should().Be("Task1064Row.Read");
        span.GetTagItem(BirkoTelemetryConventions.StoreTypeTag).Should().Be("AsyncInMemoryStore<Task1064Row>",
            "the inner store's runtime type, not the interface it was wrapped through");
        span.GetTagItem(BirkoTelemetryConventions.EntityTypeTag).Should().Be("Task1064Row");

        _metricTags.Should().NotBeEmpty();
        foreach (var tags in _metricTags)
        {
            tags[BirkoTelemetryConventions.StoreTypeTag].Should().Be("AsyncInMemoryStore<Task1064Row>");
            tags[BirkoTelemetryConventions.EntityTypeTag].Should().Be("Task1064Row");
        }
    }

    [Fact]
    public void The_sync_wrapper_names_its_span_the_same_way()
    {
        IBulkStore<Task1064Row> factoryStore = new InMemoryStore<Task1064Row>();
        var wrapper = factoryStore.WithBulkInstrumentation<IBulkStore<Task1064Row>, Task1064Row>();

        wrapper.Read();

        var span = _spans.Should().ContainSingle().Subject;
        span.DisplayName.Should().Be("Task1064Row.Read");
        span.GetTagItem(BirkoTelemetryConventions.StoreTypeTag).Should().Be("InMemoryStore<Task1064Row>");
    }

    [Theory]
    [InlineData(typeof(Dictionary<string, List<int>>), "Dictionary<String, List<Int32>>")]
    [InlineData(typeof(Task1064Row), "Task1064Row")]
    [InlineData(typeof(int[]), "Int32[]")]
    public void A_type_name_carries_no_namespace_arity_or_assembly(Type type, string expected)
    {
        StoreTypeNames.Readable(type).Should().Be(expected);
    }
}
