using System.Diagnostics;
using System.Diagnostics.Metrics;
using Birko.AI.Telemetry;
using Birko.Telemetry.OpenTelemetry;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Birko.Telemetry.OpenTelemetry.Tests;

/// <summary>
/// TASK-1063: AddBirkoOpenTelemetry collects Birko.AI's LLM spans and metrics, so a host (DraCode's ServiceDefaults)
/// needs no AddSource / AddMeter of its own.
/// </summary>
public class Task1063AiSourceTests
{
    [Fact]
    public void The_registered_name_is_the_one_BirkoAI_produces()
    {
        BirkoTelemetryConventions.AiSourceName.Should().Be(LlmTelemetryConventions.SourceName);
        BirkoTelemetryConventions.AiSourceName.Should().Be(LlmTelemetryConventions.MeterName);
    }

    [Fact]
    public void AddBirkoOpenTelemetry_listens_to_the_BirkoAI_source_and_meter()
    {
        var services = new ServiceCollection();
        services.AddBirkoOpenTelemetry(opts =>
        {
            opts.EnableOtlpTraceExporter = false;
            opts.EnableOtlpMetricsExporter = false;
            opts.EnableAspNetCoreInstrumentation = false;
            // A meter provider with no reader enables no instrument; the console exporter gives it one.
            opts.EnableConsoleMetricsExporter = true;
        });

        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<TracerProvider>();
        provider.GetRequiredService<MeterProvider>();

        using var source = new ActivitySource(LlmTelemetryConventions.SourceName);
        source.HasListeners().Should().BeTrue();

        using var meter = new Meter(LlmTelemetryConventions.MeterName);
        meter.CreateCounter<long>("task1063.probe").Enabled.Should().BeTrue();
    }
}
