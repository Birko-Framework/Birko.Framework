using System;
using System.Collections.Generic;
using System.Linq;
using Birko.Data.EventSourcing.Diffs;
using Birko.Data.Models;
using Birko.Serialization.Json;
using FluentAssertions;
using Xunit;

namespace Birko.Data.EventSourcing.Tests;

/// <summary>
/// TASK-1081 (FEATURE-025 D6, D4): the deep diff between two entity states, and applying it. Every acceptance row: a
/// scalar change, nested fields by path, list items by identity (insert, remove, change, reorder), plain-value lists as
/// sets, an order-sensitive list and a list of objects with no identity recorded whole, the bookkeeping fields never
/// counting, a serializer round trip, and apply(before, compute(before, after)) == after over generated pairs.
/// </summary>
public class Task1081EntityDifferTests
{
    public sealed class Address
    {
        public string? Street { get; set; }
        public string? City { get; set; }
        public Geo? Location { get; set; }
    }

    public sealed class Geo
    {
        public double Lat { get; set; }
        public double Lon { get; set; }
    }

    public sealed class Officer : AbstractModel
    {
        public string? Name { get; set; }
        public string? Role { get; set; }
    }

    public sealed class Nace
    {
        [DiffKey] public string? Code { get; set; }
        public string? Text { get; set; }
    }

    public sealed class Note
    {
        public string? Text { get; set; }
    }

    public sealed class Company : AbstractLogModel
    {
        public long Version { get; set; } // as an event-sourced aggregate carries (IEventSourced)
        public string? Name { get; set; }
        public decimal Capital { get; set; }
        public int? Employees { get; set; }
        public DateTime? Founded { get; set; }
        public Address? Seat { get; set; }
        public List<Officer> Officers { get; set; } = new();
        public List<Nace> Naces { get; set; } = new();
        public List<string> Tags { get; set; } = new();
        [DiffOrdered] public List<string> History { get; set; } = new();
        public List<Note> Notes { get; set; } = new();
        public Dictionary<string, string> Extra { get; set; } = new();
        public int[] Scores { get; set; } = Array.Empty<int>();
    }

    private readonly EntityDiffer _differ = new();
    private readonly SystemJsonSerializer _json = new();

    private Company Clone(Company c) => _json.Deserialize<Company>(_json.Serialize(c))!;

    private static Company Sample() => new()
    {
        Guid = Guid.Parse("00000000-0000-0000-0000-000000000001"),
        Name = "Acme",
        Capital = 25000m,
        Employees = 12,
        Founded = new DateTime(2001, 2, 3),
        Seat = new Address { Street = "Main 1", City = "Bratislava", Location = new Geo { Lat = 48.1, Lon = 17.1 } },
        Officers =
        {
            new Officer { Guid = Guid.Parse("00000000-0000-0000-0000-0000000000a1"), Name = "Ann", Role = "CEO" },
            new Officer { Guid = Guid.Parse("00000000-0000-0000-0000-0000000000a2"), Name = "Bob", Role = "CFO" },
            new Officer { Guid = Guid.Parse("00000000-0000-0000-0000-0000000000a3"), Name = "Cid", Role = "CTO" },
        },
        Naces = { new Nace { Code = "62", Text = "IT" }, new Nace { Code = "70", Text = "Consulting" } },
        Tags = { "b2b", "tech" },
        History = { "founded", "renamed" },
        Notes = { new Note { Text = "first" } },
        Extra = { ["k"] = "v" },
        Scores = new[] { 1, 2 },
    };

    private string Paths(EntityDiff d) => string.Join(" | ", d.Changes.Select(c => c.ToString()));

    [Fact]
    public void A_scalar_change_is_one_entry_with_old_and_new_and_no_change_is_empty()
    {
        var before = Sample();
        _differ.Compute(before, Clone(before)).IsEmpty.Should().BeTrue();

        var after = Clone(before);
        after.Name = "Acme Ltd";
        var diff = _differ.Compute(before, after);
        diff.Changes.Should().ContainSingle();
        var change = diff.Changes[0];
        (change.Kind, string.Join(".", change.Path), change.OldValue, change.NewValue).Should().Be((FieldChangeKind.Set, "Name", "Acme", "Acme Ltd"));
    }

    [Fact]
    public void The_bookkeeping_fields_never_count()
    {
        var before = Sample();
        var after = Clone(before);
        after.Version = 7;
        after.CreatedAt = DateTime.UtcNow;
        after.UpdatedAt = DateTime.UtcNow;
        after.PrevUpdatedAt = DateTime.UtcNow;
        _differ.Compute(before, after).IsEmpty.Should().BeTrue("they change on every save (D4)");
    }

    [Fact]
    public void A_nested_change_is_one_entry_per_field_by_path()
    {
        var before = Sample();
        var after = Clone(before);
        after.Seat!.City = "Košice";
        after.Seat.Location!.Lat = 48.7;
        Paths(_differ.Compute(before, after)).Should().Be("Seat.City Set | Seat.Location.Lat Set");

        after.Seat = null;
        var removed = _differ.Compute(before, after).Changes.Single();
        (string.Join(".", removed.Path), removed.NewValue).Should().Be(("Seat", null), "a nested object that disappears is set whole");
    }

    [Fact]
    public void Items_with_an_identity_are_matched_by_it()
    {
        var before = Sample();
        var after = Clone(before);
        after.Officers.Insert(0, new Officer { Guid = Guid.Parse("00000000-0000-0000-0000-0000000000a9"), Name = "Zed", Role = "COO" });
        after.Officers.RemoveAll(o => o.Name == "Bob");
        after.Officers.Single(o => o.Name == "Cid").Role = "CIO";

        var diff = _differ.Compute(before, after);
        Paths(diff).Should().Be(
            "Officers ItemRemoved | Officers ItemAdded | Officers[00000000-0000-0000-0000-0000000000a3].Role Set",
            "an inserted item is one addition, not every later item changed; a removal is one removal");
        diff.Changes.Single(c => c.Kind == FieldChangeKind.ItemAdded).Index.Should().Be(0);

        var naces = Clone(before);
        naces.Naces[1].Text = "Advisory";
        Paths(_differ.Compute(before, naces)).Should().Be("Naces[70].Text Set", "a [DiffKey] property is the identity");
    }

    [Fact]
    public void A_reorder_of_kept_items_is_recorded_so_apply_restores_the_order()
    {
        var before = Sample();
        var after = Clone(before);
        after.Officers.Reverse();
        var diff = _differ.Compute(before, after);
        Paths(diff).Should().Be("Officers ItemsReordered");
        _differ.Apply(before, diff).Officers.Select(o => o.Name).Should().Equal("Cid", "Bob", "Ann");
    }

    [Fact]
    public void Plain_value_lists_are_sets_and_an_ordered_list_or_items_without_identity_are_whole()
    {
        var before = Sample();
        var after = Clone(before);
        after.Tags = new List<string> { "tech", "export" };
        Paths(_differ.Compute(before, after)).Should().Be("Tags ValueRemoved | Tags ValueAdded");

        var reordered = Clone(before);
        reordered.Tags.Reverse();
        _differ.Compute(before, reordered).IsEmpty.Should().BeTrue("a set of values: a reorder alone is no change");

        var history = Clone(before);
        history.History.Reverse();
        Paths(_differ.Compute(before, history)).Should().Be("History Set", "[DiffOrdered] is recorded whole");

        var notes = Clone(before);
        notes.Notes[0].Text = "changed";
        Paths(_differ.Compute(before, notes)).Should().Be("Notes Set", "objects with no identity are recorded whole");

        var extra = Clone(before);
        extra.Extra["k"] = "w";
        Paths(_differ.Compute(before, extra)).Should().Be("Extra Set", "a dictionary is recorded whole");
    }

    [Fact]
    public void A_diff_round_trips_through_the_serializer_and_still_applies()
    {
        var before = Sample();
        var after = Mutate(Clone(before), new Random(42));
        var diff = _differ.Compute(before, after);
        var travelled = _json.Deserialize<EntityDiff>(_json.Serialize(diff))!;
        travelled.Changes.Should().HaveCount(diff.Changes.Count);
        Same(_differ.Apply(before, travelled), after);
        _json.Serialize(before).Should().Be(_json.Serialize(Sample()), "apply works on a copy");
    }

    /// <summary>The property test: for generated pairs, applying the (serialized) diff to before gives after.</summary>
    [Fact]
    public void Apply_of_compute_gives_after_for_generated_pairs()
    {
        var random = new Random(1081);
        for (var run = 0; run < 500; run++)
        {
            var before = Mutate(Sample(), random);
            var after = Mutate(Clone(before), random);
            var diff = _json.Deserialize<EntityDiff>(_json.Serialize(_differ.Compute(before, after)))!;
            Same(_differ.Apply(before, diff), after, $"run {run}: {Paths(diff)}");
        }
    }

    /// <summary>Equal as the serializer writes them, with the unordered plain lists compared as sets of values.</summary>
    private void Same(Company actual, Company expected, string because = "")
    {
        static Company Normal(Company c) { c.Tags = c.Tags.OrderBy(t => t, StringComparer.Ordinal).ToList(); c.Scores = c.Scores.OrderBy(s => s).ToArray(); return c; }
        _json.Serialize(Normal(Clone(actual))).Should().Be(_json.Serialize(Normal(Clone(expected))), because);
    }

    private static Company Mutate(Company c, Random r)
    {
        string Word() => new[] { "a", "b", "c", "d", "e" }[r.Next(5)];
        if (r.Next(3) == 0) c.Name = r.Next(4) == 0 ? null : Word();
        if (r.Next(3) == 0) c.Capital = r.Next(0, 3) * 1000.5m;
        if (r.Next(3) == 0) c.Employees = r.Next(3) == 0 ? null : r.Next(50);
        if (r.Next(4) == 0) c.Seat = r.Next(3) == 0 ? null : new Address { City = Word(), Location = r.Next(2) == 0 ? null : new Geo { Lat = r.Next(90) } };
        else if (r.Next(3) == 0 && c.Seat != null) c.Seat.Street = Word();
        for (var i = 0; i < r.Next(3); i++)
        {
            switch (r.Next(4))
            {
                case 0: c.Officers.Insert(r.Next(c.Officers.Count + 1), new Officer { Guid = Guid.NewGuid(), Name = Word() }); break;
                case 1: if (c.Officers.Count > 0) c.Officers.RemoveAt(r.Next(c.Officers.Count)); break;
                case 2: if (c.Officers.Count > 0) c.Officers[r.Next(c.Officers.Count)].Role = Word(); break;
                case 3: c.Officers = c.Officers.OrderBy(_ => r.Next()).ToList(); break;
            }
        }
        if (r.Next(3) == 0) c.Tags.Add(Word());
        if (r.Next(3) == 0 && c.Tags.Count > 0) c.Tags.RemoveAt(r.Next(c.Tags.Count));
        if (r.Next(4) == 0) c.History.Add(Word());
        if (r.Next(4) == 0) c.Notes.Add(new Note { Text = Word() });
        if (r.Next(4) == 0 && c.Naces.Count > 0) c.Naces[r.Next(c.Naces.Count)].Text = Word();
        if (r.Next(4) == 0) c.Naces.Add(new Nace { Code = "x" + r.Next(1000), Text = Word() });
        if (r.Next(4) == 0) c.Extra[Word()] = Word();
        if (r.Next(4) == 0) c.Scores = c.Scores.Append(r.Next(5)).ToArray();
        return c;
    }
}
