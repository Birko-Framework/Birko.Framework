using System;
using Birko.Logging.File;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Logging;

/// <summary>Registers <see cref="RollingFileLoggerProvider"/> (TASK-1044).</summary>
public static class RollingFileLoggingBuilderExtensions
{
    /// <summary>
    /// Writes every log entry to <paramref name="path"/>, rolling it by size (see <see cref="RollingFileLoggerOptions"/>).
    /// <c>Logging:LogLevel</c> filtering applies, and <c>Logging:BirkoRollingFile:LogLevel</c> filters this provider alone.
    /// </summary>
    /// <example><code>builder.Logging.AddBirkoRollingFile("logs/daemon.log", o => { o.MaxFileBytes = 10_000_000; o.RetainedFiles = 3; });</code></example>
    /// <exception cref="ArgumentException">No path, or the options are invalid (checked here, at registration).</exception>
    public static ILoggingBuilder AddBirkoRollingFile(this ILoggingBuilder builder, string path, Action<RollingFileLoggerOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var options = new RollingFileLoggerOptions { Path = path };
        configure?.Invoke(options);
        options.Validate();
        builder.Services.AddSingleton<ILoggerProvider>(_ => new RollingFileLoggerProvider(options));
        return builder;
    }
}
