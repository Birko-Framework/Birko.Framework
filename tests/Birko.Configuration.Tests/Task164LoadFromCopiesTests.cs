using Birko.Configuration;
using FluentAssertions;
using Xunit;

namespace Birko.Configuration.Tests
{
    /// <summary>TASK-164, SH-M283 (refuted by the user's decision): LoadFrom is a copy, unset values included. A pin.</summary>
    public class Task164LoadFromCopiesTests
    {
        [Fact]
        public void LoadFrom_copies_an_unset_value()
        {
            var target = new Settings("server", "db");

            target.LoadFrom(new Settings());

            target.Location.Should().BeEmpty(); // TASK-183 (SH-L257): unset is empty, no longer null
            target.Name.Should().BeEmpty();
        }
    }
}
