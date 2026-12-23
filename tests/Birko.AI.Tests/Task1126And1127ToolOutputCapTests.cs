using System;
using System.Linq;
using Birko.AI.Tools;
using FluentAssertions;
using Xunit;

namespace Birko.AI.Tests;

/// <summary>
/// TASK-1126: a capped tool result, note included, never exceeds the cap at any size. Measured before the fix: the note
/// reserve was at most half the cap for <c>Cap</c> and a fixed 240 for <c>CapHeadAndTail</c>, so small caps returned
/// results longer than the cap (cap 100: 133 and 200 characters). TASK-1127: a cut never leaves half a surrogate pair,
/// which is invalid in the JSON the result travels in.
/// </summary>
public sealed class Task1126And1127ToolOutputCapTests
{
    private static readonly string Long = new('x', 5_000);

    public static TheoryData<int> Caps => new() { 1, 2, 5, 8, 10, 20, 50, 100, 150, 249, 250, 251, 400, 1_000, 4_999 };

    [Theory, MemberData(nameof(Caps))]
    public void Cap_never_exceeds_the_cap(int max)
        => ToolOutput.Cap(Long, max).Length.Should().BeLessThanOrEqualTo(max);

    [Theory, MemberData(nameof(Caps))]
    public void CapHeadAndTail_never_exceeds_the_cap(int max)
        => ToolOutput.CapHeadAndTail(Long, max).Length.Should().BeLessThanOrEqualTo(max);

    [Fact]
    public void A_cap_with_room_still_says_it_cut_and_how_to_get_more()
    {
        ToolOutput.Cap(Long, 1_000, "Page it.").Should().Contain("[Result cut: showing").And.Contain("Page it.");
        ToolOutput.CapHeadAndTail(Long, 1_000).Should().Contain("omitted from the middle");
    }

    [Fact]
    public void A_small_cap_marks_the_cut_with_a_short_note()
    {
        ToolOutput.Cap(Long, 50).Should().EndWith("[cut]");
        ToolOutput.CapHeadAndTail(Long, 50).Should().Contain("[…]");
    }

    [Fact]
    public void The_full_note_counts_what_was_kept()
    {
        var capped = ToolOutput.Cap(Long, 1_000);
        var kept = capped.IndexOf('\n');
        capped.Should().Contain(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"showing {kept:N0} of 5,000 characters"));
    }

    private static bool HasLoneSurrogate(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            if (char.IsHighSurrogate(s[i]))
            {
                if (i + 1 >= s.Length || !char.IsLowSurrogate(s[i + 1])) return true;
                i++;
            }
            else if (char.IsLowSurrogate(s[i])) return true;
        }
        return false;
    }

    private static readonly string Emojis = string.Concat(Enumerable.Repeat("😀", 2_000));

    [Theory, MemberData(nameof(Caps))]
    public void Cap_never_splits_an_emoji(int max)
        => HasLoneSurrogate(ToolOutput.Cap(Emojis, max)).Should().BeFalse();

    [Theory, MemberData(nameof(Caps))]
    public void CapHeadAndTail_never_splits_an_emoji(int max)
        => HasLoneSurrogate(ToolOutput.CapHeadAndTail(Emojis, max)).Should().BeFalse();

    [Fact]
    public void Text_that_fits_or_an_unlimited_cap_is_returned_unchanged()
    {
        ToolOutput.Cap("short", 100).Should().Be("short");
        ToolOutput.Cap(Long, 0).Should().BeSameAs(Long);
        ToolOutput.CapHeadAndTail(Long, -1).Should().BeSameAs(Long);
    }
}
