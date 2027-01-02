using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Tests;

/// <summary>
/// TASK-143 (the user's decision, 2027-01-02): a store overrides the protected <c>*Core</c> seams, and overrides a public
/// CRUD member only where the base offers no seam yet. Every such override is listed here, with the task that will move
/// it to a seam. A new public override anywhere in a <c>Birko.Data.*</c> store folder fails this test, which is the
/// mechanism TASK-143 asked for ("someone remembers" was the old one), and a listed override that has gone fails it too,
/// so the list shrinks as the conversions land.
/// </summary>
public class Task143PublicCrudOverrideTests
{
    private const string Save = "TASK-1189 (SaveCore)";
    private const string ById = "TASK-1190 (ReadCore by id)";
    private const string Filter = "TASK-1191 (filter-write seams)";
    private const string NoJob = "allowed: the base does no shared job here to copy";

    /// <summary>Each public CRUD override that exists today, as "project/file: Member(parameter kind)", and why.</summary>
    private static readonly (string Key, string Why)[] Allowed =
    {
        ("Birko.Data.CosmosDB/Stores/AsyncCosmosDBStore.cs: ReadAsync(id)", ById),
        ("Birko.Data.CosmosDB/Stores/AsyncCosmosDBStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.CosmosDB/Stores/AsyncCosmosDBStore.cs: DeleteAsync(filter)", Filter),
        ("Birko.Data.CosmosDB/Stores/AsyncCosmosDBStore.cs: SaveAsync(entity)", Save),
        ("Birko.Data.CosmosDB/Stores/CosmosDBStore.cs: Read(id)", ById),
        ("Birko.Data.CosmosDB/Stores/CosmosDBStore.cs: Read(none)", NoJob),
        ("Birko.Data.CosmosDB/Stores/CosmosDBStore.cs: Update(filter)", Filter),
        ("Birko.Data.CosmosDB/Stores/CosmosDBStore.cs: Delete(filter)", Filter),
        ("Birko.Data.ElasticSearch/Stores/AsyncElasticSearchStore.cs: DeleteAsync(filter)", Filter),
        ("Birko.Data.ElasticSearch/Stores/AsyncElasticSearchStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.ElasticSearch/Stores/ElasticSearchStore.cs: Delete(filter)", Filter),
        ("Birko.Data.ElasticSearch/Stores/ElasticSearchStore.cs: Update(filter)", Filter),
        ("Birko.Data.InMemory/Stores/AbstractAsyncInMemoryStore.cs: ReadAsync(id)", ById),
        ("Birko.Data.InMemory/Stores/AbstractInMemoryStore.cs: Read(id)", ById),
        ("Birko.Data.InfluxDB/Stores/AsyncInfluxDBStore.cs: ReadAsync(id)", ById),
        ("Birko.Data.InfluxDB/Stores/AsyncInfluxDBStore.cs: SaveAsync(entity)", Save),
        ("Birko.Data.InfluxDB/Stores/InfluxDBStore.cs: Read(id)", ById),
        ("Birko.Data.JSON/Stores/AbstractAsyncJsonStore.cs: ReadAsync(none)", NoJob),
        ("Birko.Data.JSON/Stores/AbstractAsyncJsonStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.JSON/Stores/AbstractAsyncJsonStore.cs: UpdateAllAsync(other)", NoJob),
        ("Birko.Data.JSON/Stores/AbstractJsonStore.cs: Read(id)", ById),
        ("Birko.Data.JSON/Stores/AbstractJsonStore.cs: Update(filter)", Filter),
        ("Birko.Data.JSON/Stores/AbstractJsonStore.cs: UpdateAll(other)", NoJob),
        ("Birko.Data.MongoDB/Stores/AsyncMongoDBStore.cs: SaveAsync(entity)", Save),
        ("Birko.Data.MongoDB/Stores/AsyncMongoDBStore.cs: DeleteAsync(filter)", Filter),
        ("Birko.Data.MongoDB/Stores/AsyncMongoDBStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.MongoDB/Stores/MongoDBStore.cs: Delete(filter)", Filter),
        ("Birko.Data.MongoDB/Stores/MongoDBStore.cs: Update(filter)", Filter),
        ("Birko.Data.RavenDB/Stores/AsyncRavenDBStore.cs: ReadAsync(id)", ById),
        ("Birko.Data.RavenDB/Stores/AsyncRavenDBStore.cs: SaveAsync(entity)", Save),
        ("Birko.Data.RavenDB/Stores/AsyncRavenDBStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.RavenDB/Stores/AsyncRavenDBStore.cs: UpdateAllAsync(other)", NoJob),
        ("Birko.Data.RavenDB/Stores/RavenDBStore.cs: Read(id)", ById),
        ("Birko.Data.RavenDB/Stores/RavenDBStore.cs: Read(none)", NoJob),
        ("Birko.Data.RavenDB/Stores/RavenDBStore.cs: Update(filter)", Filter),
        ("Birko.Data.RavenDB/Stores/RavenDBStore.cs: UpdateAll(other)", NoJob),
        ("Birko.Data.SQL.Caching/Stores/CachedAsyncDataBaseBulkStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.SQL.Caching/Stores/CachedAsyncDataBaseBulkStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.SQL.Caching/Stores/CachedAsyncDataBaseBulkStore.cs: DeleteAsync(filter)", Filter),
        ("Birko.Data.XML/Stores/AbstractAsyncXmlStore.cs: ReadAsync(none)", NoJob),
        ("Birko.Data.XML/Stores/AbstractAsyncXmlStore.cs: UpdateAsync(filter)", Filter),
        ("Birko.Data.XML/Stores/AbstractAsyncXmlStore.cs: UpdateAllAsync(other)", NoJob),
        ("Birko.Data.XML/Stores/AbstractXmlStore.cs: Read(id)", ById),
        ("Birko.Data.XML/Stores/AbstractXmlStore.cs: Update(filter)", Filter),
        ("Birko.Data.XML/Stores/AbstractXmlStore.cs: UpdateAll(other)", NoJob),
    };

    private static readonly Regex PublicCrudOverride = new(
        @"public override\s+(?:async\s+)?[\w<>?,\s\[\]\.]+?\s(Create|Read|Update|Delete|Save|Count|Exists|UpdateAll|DeleteAll|ReadFirst)(Async)?\s*\(([^)]*)\)",
        RegexOptions.Compiled);

    private static DirectoryInfo Root()
    {
        for (var probe = new DirectoryInfo(AppContext.BaseDirectory); probe != null; probe = probe.Parent)
            foreach (var root in new[] { probe.FullName, Path.Combine(probe.FullName, "Framework") })
                if (Directory.Exists(Path.Combine(root, "Birko.Data.Stores"))) return new DirectoryInfo(root);
        throw new InvalidOperationException("the framework root (holding Birko.Data.Stores) was not found above " + AppContext.BaseDirectory);
    }

    private static string Kind(string parameters)
    {
        if (parameters.Contains("Expression<Func<T, bool>>")) return "filter";
        if (Regex.IsMatch(parameters, @"\bGuid guid\b")) return "id";
        if (Regex.IsMatch(parameters, @"\bT data\b")) return "entity";
        var trimmed = parameters.Trim();
        return trimmed.Length == 0 || trimmed == "CancellationToken ct = default" ? "none" : "other";
    }

    private static List<string> Found()
    {
        var root = Root();
        return root.GetDirectories("Birko.Data.*")
            .SelectMany(project => new[] { "Stores", "Store" }.Select(folder => Path.Combine(project.FullName, folder)))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.GetFiles(folder, "*.cs"))
            .OrderBy(path => path, StringComparer.Ordinal)
            .SelectMany(path =>
            {
                var relative = Path.GetRelativePath(root.FullName, path).Replace('\\', '/');
                return PublicCrudOverride.Matches(File.ReadAllText(path))
                    .Select(m => $"{relative}: {m.Groups[1].Value}{m.Groups[2].Value}({Kind(m.Groups[3].Value)})");
            })
            .ToList();
    }

    [Fact]
    public void Every_public_CRUD_override_is_listed_with_the_task_that_moves_it_to_a_seam()
    {
        var found = Found();
        var unlisted = found.GroupBy(k => k).Where(g => g.Count() > Allowed.Count(a => a.Key == g.Key)).Select(g => g.Key).ToList();

        unlisted.Should().BeEmpty(
            "a store overrides the protected *Core seams (CLAUDE.md § Conventions); a public CRUD override repeats the base " +
            "class's shared job by hand, and two defects came from that copying (TASK-720, TASK-1183). Override the seam, " +
            "or add the seam the base lacks");
    }

    [Fact]
    public void No_listed_override_is_gone_so_the_list_shrinks_as_the_seams_land()
    {
        var found = Found();
        var gone = Allowed.GroupBy(a => a.Key).Where(g => g.Count() > found.Count(k => k == g.Key)).Select(g => g.Key).ToList();

        gone.Should().BeEmpty("an override that moved to a seam leaves this list in the same change");
    }
}
