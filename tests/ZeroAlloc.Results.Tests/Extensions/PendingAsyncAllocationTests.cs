using Xunit;
using ZeroAlloc.Results;
using ZeroAlloc.Results.Extensions;
using ZeroAlloc.TestHelpers;

namespace ZeroAlloc.Results.Tests.Extensions;

/// <summary>
/// Pins what the async combinators allocate when the inner <see cref="ValueTask"/> is still pending.
/// Each pending call boxes the state machine of the <c>async</c> wrapper, once per link of a chain.
/// The completed path is 0 B and is gated in <see cref="CombinatorAllocationTests"/>.
/// </summary>
/// <remarks>
/// The inner tasks come from pre-built <see cref="TaskCompletionSource{TResult}"/> instances and
/// stay pending while the gate measures. The gate measures the synchronous part of each call, which
/// is where the box is allocated; the tasks are completed afterwards. A pooled method builder would
/// remove the box, but it changes what a caller sees when it calls GetAwaiter().GetResult() on a
/// pending ValueTask, so it needs a major version. These figures are the price until then.
/// </remarks>
public class PendingAsyncAllocationTests
{
    private const int Calls = 1_000;

    private static readonly Result<int, string> Ok = Result<int, string>.Success(5);
    private static readonly Result<int, string> Err = Result<int, string>.Failure("err");

    [Fact]
    public async Task MapAsync_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<int, ValueTask<int>> map = _ => pending.Next();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 152 B: the AsyncStateMachineBox of MapAsync: the state machine with the Result, the delegate and the awaiter.
        AllocationGate.AssertBudget(152, Calls, () => tasks[i++] = Ok.MapAsync(map), "MapAsync (pending)");

        pending.CompleteAll(1);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task BindAsync_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<Result<int, string>>(GateCalls() * 4);
        Func<int, ValueTask<Result<int, string>>> bind = _ => pending.Next();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 168 B: the AsyncStateMachineBox of BindAsync, larger than MapAsync because it awaits a ValueTask<Result>.
        AllocationGate.AssertBudget(168, Calls, () => tasks[i++] = Ok.BindAsync(bind), "BindAsync (pending)");

        pending.CompleteAll(Ok);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task TapAsync_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<int, ValueTask> tap = _ => pending.NextVoid();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 152 B: the AsyncStateMachineBox of TapAsync.
        AllocationGate.AssertBudget(152, Calls, () => tasks[i++] = Ok.TapAsync(tap), "TapAsync (pending)");

        pending.CompleteAll(1);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task TapErrorAsync_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<string, ValueTask> tap = _ => pending.NextVoid();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 152 B: the AsyncStateMachineBox of TapErrorAsync.
        AllocationGate.AssertBudget(152, Calls, () => tasks[i++] = Err.TapErrorAsync(tap), "TapErrorAsync (pending)");

        pending.CompleteAll(1);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task MatchAsync_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<int, ValueTask<int>> onSuccess = _ => pending.Next();
        Func<string, ValueTask<int>> onFailure = static _ => new ValueTask<int>(-1);
        var tasks = new ValueTask<int>[pending.Capacity];
        var i = 0;

        // 144 B: the AsyncStateMachineBox of MatchAsync.
        AllocationGate.AssertBudget(144, Calls, () => tasks[i++] = Ok.MatchAsync(onSuccess, onFailure), "MatchAsync (pending)");

        pending.CompleteAll(1);
        foreach (var t in tasks.AsSpan(0, i).ToArray())
            await t.ConfigureAwait(true);
    }

    [Fact]
    public async Task ContinuationMap_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<Result<int, string>>(GateCalls() * 4);
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 184 B: the AsyncStateMachineBox of ValueTask<Result>.Map, which holds the awaited Result as well.
        AllocationGate.AssertBudget(
            184, Calls, () => tasks[i++] = pending.Next().Map(static x => x * 2), "ValueTask<Result>.Map (pending)");

        pending.CompleteAll(Ok);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task ContinuationBind_Pending_BoxesOneStateMachine()
    {
        var pending = new Pending<Result<int, string>>(GateCalls() * 4);
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 184 B: the AsyncStateMachineBox of ValueTask<Result>.Bind.
        AllocationGate.AssertBudget(
            184, Calls, () => tasks[i++] = pending.Next().Bind(static x => Result<int, string>.Success(x + 1)),
            "ValueTask<Result>.Bind (pending)");

        pending.CompleteAll(Ok);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task MapAsyncThenBind_Pending_BoxesOneStateMachinePerLink()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<int, ValueTask<int>> map = _ => pending.Next();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 336 B: two boxes, 152 B for MapAsync and 184 B for the Bind continuation that awaits it.
        AllocationGate.AssertBudget(
            336, Calls,
            () => tasks[i++] = Ok.MapAsync(map).Bind(static x => Result<int, string>.Success(x + 1)),
            "MapAsync then Bind (pending)");

        pending.CompleteAll(1);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public async Task MapAsyncThenMapThenBind_Pending_BoxesOneStateMachinePerLink()
    {
        var pending = new Pending<int>(GateCalls() * 4);
        Func<int, ValueTask<int>> map = _ => pending.Next();
        var tasks = new ValueTask<Result<int, string>>[pending.Capacity];
        var i = 0;

        // 520 B: three boxes, 152 B for MapAsync and 184 B for each of the Map and Bind continuations.
        AllocationGate.AssertBudget(
            520, Calls,
            () => tasks[i++] = Ok.MapAsync(map).Map(static x => x * 2).Bind(static x => Result<int, string>.Success(x + 1)),
            "MapAsync then Map then Bind (pending)");

        pending.CompleteAll(1);
        await DrainAsync(tasks.AsSpan(0, i).ToArray()).ConfigureAwait(true);
    }

    [Fact]
    public void CompletedInner_StaysZeroAlloc_ThroughAChain()
    {
        // The other side of the pending figures above: when the inner ValueTask has already completed
        // no box is allocated, however long the chain is.
        AllocationGate.AssertBudgetValueTask(0, Calls,
            () => Ok.MapAsync(static x => new ValueTask<int>(x * 2)).Bind(static x => Result<int, string>.Success(x + 1)),
            "MapAsync then Bind (completed)");
        AllocationGate.AssertBudgetValueTask(0, Calls,
            () => Ok.MapAsync(static x => new ValueTask<int>(x * 2)).Map(static x => x * 2)
                .Bind(static x => Result<int, string>.Success(x + 1)),
            "MapAsync then Map then Bind (completed)");
    }

    /// <summary>The number of calls the gate makes, so the task arrays can be sized before measuring.</summary>
    private static int GateCalls()
    {
        var calls = 0;
        AllocationGate.AssertBudget(0, Calls, () => calls++, "counting the gate's calls");
        return calls;
    }

    private static async Task DrainAsync(ValueTask<Result<int, string>>[] tasks)
    {
        foreach (var t in tasks)
            await t.ConfigureAwait(false);
    }

    private sealed class Pending<T>
    {
        private readonly TaskCompletionSource<T>[] _sources;
        private int _next;

        public Pending(int capacity)
        {
            _sources = new TaskCompletionSource<T>[capacity];
            for (var n = 0; n < capacity; n++)
                _sources[n] = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public int Capacity => _sources.Length;

        public ValueTask<T> Next() => new(_sources[_next++].Task);

        public ValueTask NextVoid() => new((Task)_sources[_next++].Task);

        public void CompleteAll(T value)
        {
            foreach (var source in _sources)
                source.TrySetResult(value);
        }
    }
}
