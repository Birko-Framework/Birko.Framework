using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Birko.EventBus.Live;
using FluentAssertions;
using Xunit;

namespace Birko.EventBus.Tests
{
    /// <summary>
    /// TASK-1033 — <see cref="KeyedEventBroadcaster{TKey, TEvent}"/>'s key selector (<c>Publish(event)</c>) and its
    /// <see cref="KeyedEventBroadcaster{TKey, TEvent}.Unwatched"/> hook, asked for by DraCode so its run registry can adopt
    /// a run at the event that starts it (DraCode TASK-131 / TASK-184).
    /// </summary>
    public class KeyedEventBroadcasterKeyOfAndUnwatchedTests
    {
        private sealed record RunEvent(Guid RunId, string Name);

        private static async Task<List<LiveEvent<T>>> Drain<T>(LiveEventSubscription<T> subscription)
        {
            var events = new List<LiveEvent<T>>();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await foreach (var e in subscription.ReadAllAsync(cts.Token)) events.Add(e);
            return events;
        }

        // ---- keyOf -------------------------------------------------------------------------------------------------

        [Fact]
        public async Task Publish_of_an_event_routes_it_by_the_key_selector()
        {
            var broadcaster = new KeyedEventBroadcaster<Guid, RunEvent>(keyOf: e => e.RunId);
            var mine = Guid.NewGuid();
            var other = Guid.NewGuid();
            using var subscription = broadcaster.Subscribe(mine);
            using var otherSubscription = broadcaster.Subscribe(other);

            broadcaster.Publish(new RunEvent(mine, "started")).Should().BeTrue();
            broadcaster.Publish(new RunEvent(other, "elsewhere")).Should().BeTrue();
            broadcaster.Publish(new RunEvent(mine, "finished")).Should().BeTrue();
            broadcaster.Publish(new RunEvent(Guid.NewGuid(), "nobody")).Should().BeFalse();
            broadcaster.Complete(mine);

            (await Drain(subscription)).Select(e => (e.Sequence, e.Event.Name))
                .Should().Equal((1L, "started"), (2L, "finished"));
        }

        [Fact]
        public void Publish_of_an_event_without_a_key_selector_throws()
        {
            var broadcaster = new KeyedEventBroadcaster<Guid, RunEvent>();

            var act = () => broadcaster.Publish(new RunEvent(Guid.NewGuid(), "x"));

            act.Should().Throw<InvalidOperationException>().WithMessage("*keyOf*");
        }

        [Fact]
        public async Task The_keyed_Publish_still_works_on_a_broadcaster_with_a_selector()
        {
            var broadcaster = new KeyedEventBroadcaster<Guid, RunEvent>(keyOf: e => e.RunId);
            var run = Guid.NewGuid();
            using var subscription = broadcaster.Subscribe(run);

            broadcaster.Publish(run, new RunEvent(Guid.Empty, "routed by the argument")).Should().BeTrue();
            broadcaster.Complete(run);

            (await Drain(subscription)).Should().ContainSingle().Which.Event.Name.Should().Be("routed by the argument");
        }

        // ---- Unwatched ---------------------------------------------------------------------------------------------

        [Fact]
        public async Task A_hook_that_subscribes_receives_the_same_event_as_sequence_1()
        {
            var broadcaster = new KeyedEventBroadcaster<Guid, RunEvent>(keyOf: e => e.RunId);
            LiveEventSubscription<RunEvent>? adopted = null;
            broadcaster.Unwatched = (key, _) => adopted = broadcaster.Subscribe(key);
            var run = Guid.NewGuid();

            broadcaster.Publish(new RunEvent(run, "started")).Should().BeTrue("the hook subscribed, so the event went somewhere");
            broadcaster.Publish(new RunEvent(run, "step")).Should().BeTrue();
            broadcaster.Complete(run);

            adopted.Should().NotBeNull();
            (await Drain(adopted!)).Select(e => (e.Sequence, e.Event.Name)).Should().Equal((1L, "started"), (2L, "step"));
        }

        [Fact]
        public void A_hook_that_declines_leaves_the_event_discarded_and_Publish_false()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            var calls = new List<(string, string)>();
            broadcaster.Unwatched = (key, e) => calls.Add((key, e));

            broadcaster.Publish("run", "ignored").Should().BeFalse();

            calls.Should().Equal(("run", "ignored"));
            broadcaster.SubscriberCount("run").Should().Be(0);
        }

        [Fact]
        public async Task A_declined_event_numbers_nothing_so_a_later_subscriber_still_starts_at_1()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            broadcaster.Unwatched = (_, _) => { };
            broadcaster.Publish("run", "dropped").Should().BeFalse();

            using var subscription = broadcaster.Subscribe("run");
            broadcaster.Publish("run", "first").Should().BeTrue();
            broadcaster.Complete("run");

            (await Drain(subscription)).Should().Equal(new LiveEvent<string>(1, "first"));
        }

        [Fact]
        public void A_throwing_hook_is_swallowed()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            broadcaster.Unwatched = (_, _) => throw new InvalidOperationException("the hook failed");

            var act = () => broadcaster.Publish("run", "x");

            act.Should().NotThrow();
            broadcaster.Publish("run", "x").Should().BeFalse();
            broadcaster.UnwatchedFailures.Should().Be(2, "a swallowed failure is still counted, so a failing adopter is visible");
        }

        [Fact]
        public void A_selector_that_returns_null_throws_naming_the_selector_and_a_null_key_publishes_nothing()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string?>(keyOf: e => e!);
            var calls = 0;
            broadcaster.Unwatched = (_, _) => calls++;

            var act = () => broadcaster.Publish((string?)null);
            act.Should().Throw<InvalidOperationException>().WithMessage("*keyOf*null*");

            broadcaster.Publish(null!, "x").Should().BeFalse("Publish(key, event) never throws, a null key included");
            calls.Should().Be(0);
        }

        [Fact]
        public async Task A_throwing_hook_that_subscribed_first_still_gets_the_event()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            LiveEventSubscription<string>? adopted = null;
            broadcaster.Unwatched = (key, _) => { adopted = broadcaster.Subscribe(key); throw new InvalidOperationException("late"); };

            broadcaster.Publish("run", "x").Should().BeTrue("the subscription exists whatever the hook did afterwards");
            broadcaster.Complete("run");

            (await Drain(adopted!)).Should().Equal(new LiveEvent<string>(1, "x"));
        }

        [Fact]
        public void The_hook_is_not_called_while_the_key_has_a_subscriber()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            var calls = 0;
            broadcaster.Unwatched = (_, _) => calls++;
            using var subscription = broadcaster.Subscribe("run");

            broadcaster.Publish("run", "a").Should().BeTrue();
            broadcaster.Publish("run", "b").Should().BeTrue();

            calls.Should().Be(0);
        }

        [Fact]
        public async Task The_hook_is_called_again_once_the_last_subscriber_left_and_the_key_was_forgotten()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            var adoptions = new List<LiveEventSubscription<string>>();
            broadcaster.Unwatched = (key, _) => adoptions.Add(broadcaster.Subscribe(key));

            broadcaster.Publish("run", "first life").Should().BeTrue();
            adoptions.Should().HaveCount(1);
            adoptions[0].Dispose();

            broadcaster.Publish("run", "second life").Should().BeTrue();
            adoptions.Should().HaveCount(2);
            broadcaster.Complete("run");

            (await Drain(adoptions[1])).Should().Equal(new LiveEvent<string>(1, "second life"));
        }

        [Fact]
        public async Task A_publish_from_inside_the_hook_for_the_same_key_does_not_call_the_hook_again()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            var calls = 0;
            bool? nested = null;
            LiveEventSubscription<string>? adopted = null;
            broadcaster.Unwatched = (key, _) =>
            {
                calls++;
                nested = broadcaster.Publish(key, "from inside, before subscribing");
                adopted = broadcaster.Subscribe(key);
            };

            broadcaster.Publish("run", "outer").Should().BeTrue();
            broadcaster.Complete("run");

            calls.Should().Be(1, "the nested publish must not recurse into the hook");
            nested.Should().BeFalse("nobody watched the key yet, and the hook is not asked twice");
            (await Drain(adopted!)).Should().Equal(new LiveEvent<string>(1, "outer"));
        }

        [Fact]
        public void A_publish_from_inside_the_hook_for_ANOTHER_key_calls_the_hook_for_that_key()
        {
            var broadcaster = new KeyedEventBroadcaster<string, string>();
            var seen = new List<string>();
            broadcaster.Unwatched = (key, _) =>
            {
                seen.Add(key);
                if (key == "parent") broadcaster.Publish("child", "spawned");
            };

            broadcaster.Publish("parent", "x");

            seen.Should().Equal("parent", "child");
        }

        [Fact]
        public async Task Concurrent_first_publishes_on_one_key_deliver_every_event_once_and_do_not_deadlock()
        {
            const int publishers = 16;
            for (var round = 0; round < 50; round++)
            {
                var broadcaster = new KeyedEventBroadcaster<string, int>(capacity: publishers * 2);
                var adopted = new ConcurrentDictionary<string, Lazy<LiveEventSubscription<int>>>();
                var hookCalls = 0;
                // An adopter that subscribes at most once, as the property's remarks require: concurrent first publishes
                // may each call it, and GetOrAdd's factory alone may run on every racing thread, hence the Lazy.
                broadcaster.Unwatched = (key, ignored) =>
                {
                    Interlocked.Increment(ref hookCalls);
                    _ = adopted.GetOrAdd(key, k => new Lazy<LiveEventSubscription<int>>(() => broadcaster.Subscribe(k))).Value;
                };

                using var start = new ManualResetEventSlim(false);
                var results = new bool[publishers];
                var tasks = Enumerable.Range(0, publishers).Select(i => Task.Run(() =>
                {
                    start.Wait();
                    results[i] = broadcaster.Publish("run", i);
                })).ToArray();
                start.Set();
                var all = Task.WhenAll(tasks);
                (await Task.WhenAny(all, Task.Delay(TimeSpan.FromSeconds(10)))).Should().BeSameAs(all, "no publisher may deadlock");
                tasks.Should().OnlyContain(t => t.IsCompletedSuccessfully);

                broadcaster.SubscriberCount("run").Should().Be(1, "the adopter subscribed once however many publishers raced");
                broadcaster.Complete("run");
                var events = await Drain(adopted["run"].Value);

                results.Should().OnlyContain(r => r, "every publish found the adopted subscriber");
                events.Select(e => e.Event).Should().BeEquivalentTo(Enumerable.Range(0, publishers), "each event exactly once");
                events.Select(e => e.Sequence).Should().Equal(Enumerable.Range(1, publishers).Select(i => (long)i));
                broadcaster.SubscriberCount("run").Should().Be(0);
                hookCalls.Should().BeInRange(1, publishers);
            }
        }
    }
}
