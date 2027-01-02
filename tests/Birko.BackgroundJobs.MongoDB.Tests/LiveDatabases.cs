using System;
using System.Collections.Generic;
using MongoDB.Driver;

namespace Birko.BackgroundJobs.MongoDB.Tests;

/// <summary>
/// TASK-1192: the databases one test class creates, dropped when it is disposed. The job-queue tests made a database per
/// test and never dropped it. A drop that fails throws, so a leak is visible instead of swallowed.
/// </summary>
internal sealed class LiveDatabases : IDisposable
{
    private readonly List<string> _names = new();

    public static string? Host => Environment.GetEnvironmentVariable("BIRKO_MONGO_HOST");

    public string New()
    {
        var name = "birko_jobs_" + Guid.NewGuid().ToString("N");
        _names.Add(name);
        return name;
    }

    public void Dispose()
    {
        if (string.IsNullOrWhiteSpace(Host) || _names.Count == 0) return;
        var client = new MongoClient(new Birko.Data.MongoDB.Stores.Settings(Host!, _names[0]).GetConnectionString());
        foreach (var name in _names) client.DropDatabase(name);
    }
}
