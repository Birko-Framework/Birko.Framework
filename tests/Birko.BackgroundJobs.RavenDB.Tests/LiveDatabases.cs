using System;
using System.Collections.Generic;
using System.Threading;
using Raven.Client.Documents;
using Raven.Client.ServerWide.Operations;

namespace Birko.BackgroundJobs.RavenDB.Tests;

/// <summary>
/// TASK-1192: the databases one test class creates, deleted when it is disposed. The job-queue tests made a database per
/// test and never dropped it; 166 piled up on a local server, which then timed out unrelated suites. A delete the server
/// does not confirm in time is retried, and a delete that still fails throws, so a leak is visible instead of swallowed.
/// </summary>
internal sealed class LiveDatabases : IDisposable
{
    private readonly List<string> _names = new();

    public static string? Url => Environment.GetEnvironmentVariable("BIRKO_RAVEN_URL");

    public string New()
    {
        var name = "birko_jobs_" + Guid.NewGuid().ToString("N");
        _names.Add(name);
        return name;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Url) || _names.Count == 0) return;
        using var admin = new DocumentStore { Urls = new[] { Url! } }.Initialize();
        foreach (var name in _names)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    admin.Maintenance.Server.Send(new DeleteDatabasesOperation(name, hardDelete: true, timeToWaitForConfirmation: TimeSpan.FromSeconds(30)));
                    break;
                }
                catch (Exception) when (attempt < 3)
                {
                    Thread.Sleep(TimeSpan.FromSeconds(attempt));
                }
            }
        }
    }
}
