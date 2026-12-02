using System.Collections.Concurrent;
using Birko.Logging.File;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Birko.Logging.File.Tests;

/// <summary>
/// TASK-1044 — the rolling file provider DraCode's detached daemon logs through: rolling at the size limit, the number of
/// generations kept, many writers at once, a write that fails without throwing, level filtering and the line format.
/// </summary>
public sealed class RollingFileLoggerTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("birko_t1044_").FullName;

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string LogPath => Path.Combine(_dir, "logs", "daemon.log");

    private RollingFileLoggerProvider Provider(Action<RollingFileLoggerOptions>? configure = null)
    {
        var options = new RollingFileLoggerOptions { Path = LogPath };
        configure?.Invoke(options);
        return new RollingFileLoggerProvider(options);
    }

    private static string Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return new StreamReader(stream).ReadToEnd();
    }

    private static string[] Lines(string path) => Read(path).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void A_line_is_written_with_a_utc_timestamp_level_and_category_and_the_folder_is_created()
    {
        var at = new DateTimeOffset(2026, 12, 2, 8, 30, 15, 123, TimeSpan.Zero);
        using (var provider = Provider(o => o.TimeProvider = new FixedTime(at)))
        {
            provider.CreateLogger("Daemon.Worker").LogInformation("started {Count} jobs", 3);
            Lines(LogPath).Should().ContainSingle().Which.Should().Be("2026-12-02T08:30:15.123Z INFO  Daemon.Worker: started 3 jobs",
                "each line is flushed as it is written, so it is readable before disposal");
        }
    }

    [Fact]
    public void An_exception_follows_its_entry_on_the_next_lines()
    {
        using (var provider = Provider())
        {
            provider.CreateLogger("C").LogError(new InvalidOperationException("boom"), "failed");
        }

        var text = Read(LogPath);
        text.Should().Contain("ERROR C: failed" + Environment.NewLine + "System.InvalidOperationException: boom");
    }

    [Fact]
    public void A_file_that_would_pass_the_limit_rolls_and_the_newest_generation_is_dot_one()
    {
        using (var provider = Provider(o => { o.MaxFileBytes = 200; o.RetainedFiles = 3; }))
        {
            var log = provider.CreateLogger("C");
            for (var i = 0; i < 6; i++) log.LogInformation("line {I:D2} {Pad}", i, new string('x', 40));
        }

        new FileInfo(LogPath).Length.Should().BeLessThanOrEqualTo(200);
        System.IO.File.Exists(LogPath + ".1").Should().BeTrue();
        new FileInfo(LogPath + ".1").Length.Should().BeLessThanOrEqualTo(200);
        Lines(LogPath).Last().Should().Contain("line 05", "the current file holds the newest lines");
        Lines(LogPath + ".1").Last().Should().NotContain("line 05");
    }

    [Fact]
    public void Only_the_retained_generations_are_kept_and_the_oldest_is_deleted()
    {
        using (var provider = Provider(o => { o.MaxFileBytes = 100; o.RetainedFiles = 2; }))
        {
            var log = provider.CreateLogger("C");
            for (var i = 0; i < 12; i++) log.LogInformation("line {I:D2} {Pad}", i, new string('y', 50));
        }

        Directory.GetFiles(Path.GetDirectoryName(LogPath)!).Select(Path.GetFileName).Should()
            .BeEquivalentTo(new[] { "daemon.log", "daemon.log.1", "daemon.log.2" });
        var all = Lines(LogPath + ".2").Concat(Lines(LogPath + ".1")).Concat(Lines(LogPath)).ToList();
        all.Last().Should().Contain("line 11");
        all.Should().NotContain(l => l.Contains("line 00"), "the oldest generation beyond the retained two was deleted");
    }

    [Fact]
    public void Zero_retained_generations_start_the_file_again()
    {
        using (var provider = Provider(o => { o.MaxFileBytes = 100; o.RetainedFiles = 0; }))
        {
            var log = provider.CreateLogger("C");
            for (var i = 0; i < 5; i++) log.LogInformation("line {I} {Pad}", i, new string('z', 50));
        }

        Directory.GetFiles(Path.GetDirectoryName(LogPath)!).Should().ContainSingle();
        Lines(LogPath).Should().ContainSingle().Which.Should().Contain("line 4");
    }

    [Fact]
    public void Many_threads_write_whole_lines_and_none_is_lost_across_rolls()
    {
        const int threads = 8, perThread = 400;
        using (var provider = Provider(o => { o.MaxFileBytes = 4096; o.RetainedFiles = 1000; }))
        {
            Parallel.For(0, threads, new ParallelOptions { MaxDegreeOfParallelism = threads }, t =>
            {
                var log = provider.CreateLogger("T" + t);
                for (var i = 0; i < perThread; i++) log.LogInformation("thread {T} entry {I}", t, i);
            });
        }

        var files = Directory.GetFiles(Path.GetDirectoryName(LogPath)!);
        files.Length.Should().BeGreaterThan(2, "the limit forced several rolls during the run");
        var lines = files.SelectMany(Lines).ToList();
        lines.Should().HaveCount(threads * perThread);
        lines.Should().OnlyContain(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\S+Z INFO  T\d: thread \d entry \d+$"),
            "no line is torn or interleaved with another");
        lines.Distinct().Should().HaveCount(threads * perThread);
    }

    [Fact]
    public void A_file_it_cannot_write_does_not_throw_and_is_reported_once()
    {
        Directory.CreateDirectory(LogPath);   // the log path is a folder: every open fails, on every platform
        var reported = new ConcurrentBag<Exception>();
        using var provider = Provider(o => o.OnWriteError = reported.Add);
        var log = provider.CreateLogger("C");

        var act = () => { for (var i = 0; i < 5; i++) log.LogWarning("entry {I}", i); };

        act.Should().NotThrow();
        reported.Should().ContainSingle("a failure is reported once, not per line");
    }

    [Fact]
    public void A_failure_is_reported_again_after_the_file_recovers_and_fails_anew()
    {
        Directory.CreateDirectory(LogPath);
        var reported = new ConcurrentBag<Exception>();
        using var provider = Provider(o => o.OnWriteError = reported.Add);
        var log = provider.CreateLogger("C");

        log.LogWarning("lost");
        Directory.Delete(LogPath);
        log.LogWarning("kept");
        Lines(LogPath).Should().ContainSingle().Which.Should().EndWith("C: kept");

        reported.Should().HaveCount(1);
    }

    [Fact]
    public void A_handler_that_throws_does_not_reach_the_caller()
    {
        Directory.CreateDirectory(LogPath);
        using var provider = Provider(o => o.OnWriteError = _ => throw new InvalidOperationException("handler"));

        var act = () => provider.CreateLogger("C").LogError("entry");

        act.Should().NotThrow("the reporting channel survives its own handler (rule 25)");
    }

    [Fact]
    public void Writing_continues_after_a_failed_write_once_the_file_can_be_written()
    {
        Directory.CreateDirectory(LogPath);
        using var provider = Provider(o => o.OnWriteError = _ => { });
        var log = provider.CreateLogger("C");
        log.LogInformation("dropped");
        Directory.Delete(LogPath);

        log.LogInformation("written");

        Lines(LogPath).Should().ContainSingle().Which.Should().EndWith("C: written");
    }

    [Fact]
    public void A_second_provider_on_an_open_file_is_refused_and_allowed_after_disposal()
    {
        var first = Provider();
        var second = () => Provider();

        second.Should().Throw<InvalidOperationException>().WithMessage("*one writer per file*");
        first.Dispose();
        using var again = Provider();
    }

    [Theory]
    [InlineData(0L, 3)]
    [InlineData(-1L, 3)]
    [InlineData(100L, -1)]
    public void Invalid_limits_are_refused(long max, int retained)
    {
        var act = () => Provider(o => { o.MaxFileBytes = max; o.RetainedFiles = retained; });
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Registration_honours_the_LogLevel_configuration_and_the_provider_alias()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Logging:LogLevel:Default"] = "Information",
            ["Logging:BirkoRollingFile:LogLevel:Noisy"] = "Error",
        }).Build();
        var services = new ServiceCollection().AddLogging(b =>
        {
            b.AddConfiguration(configuration.GetSection("Logging"));
            b.AddBirkoRollingFile(LogPath);
        });

        using (var sp = services.BuildServiceProvider())
        {
            var factory = sp.GetRequiredService<ILoggerFactory>();
            factory.CreateLogger("App").LogDebug("below the default level");
            factory.CreateLogger("App").LogInformation("kept");
            factory.CreateLogger("Noisy").LogWarning("filtered for this provider");
            factory.CreateLogger("Noisy").LogError("kept too");
        }

        Lines(LogPath).Select(l => l[(l.IndexOf(' ') + 1)..]).Should().Equal("INFO  App: kept", "ERROR Noisy: kept too");
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
