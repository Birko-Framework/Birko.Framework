using System;
using Birko.Data.Models;
using FluentAssertions;
using Xunit;

namespace Birko.Data.Core.Tests;

/// <summary>
/// TASK-452: <see cref="StoreOwned.Detach{T}"/> is the one producer of TASK-313's rule, used by the localization decorator
/// and both ViewModel repository trees. The copy must be a different instance and must carry state a property-wise copy
/// would drop: a property with no public setter, and a private field.
/// </summary>
public class Task452StoreOwnedDetachTests
{
    private sealed class Sealed : AbstractModel
    {
        private string _secret = "";
        public string Name { get; set; } = "";
        public int Version { get; private set; }
        public void Stamp(int version, string secret) { Version = version; _secret = secret; }
        public string Secret => _secret;
    }

    [Fact]
    public void The_copy_is_another_instance_and_writing_to_it_leaves_the_original()
    {
        var original = new Sealed { Guid = Guid.NewGuid(), Name = "stored" };
        var copy = StoreOwned.Detach(original);

        copy.Should().NotBeSameAs(original);
        copy.Name = "changed";
        original.Name.Should().Be("stored");
    }

    [Fact]
    public void The_copy_keeps_a_property_without_a_public_setter_and_a_private_field()
    {
        var original = new Sealed { Guid = Guid.NewGuid(), Name = "n" };
        original.Stamp(7, "kept");

        var copy = StoreOwned.Detach(original);

        copy.Guid.Should().Be(original.Guid);
        copy.Version.Should().Be(7);
        copy.Secret.Should().Be("kept");
    }

    [Fact]
    public void Null_is_refused()
    {
        var act = () => StoreOwned.Detach<Sealed>(null!);
        act.Should().Throw<ArgumentNullException>();
    }
}
