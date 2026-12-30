using Xunit;
using ZeroAlloc.TestHelpers;

namespace ZeroAlloc.Results.Tests;

/// <summary>
/// Asserts the claim in the README and in docs/performance.md that constructing and consuming every
/// result type is 0 B, on the success path and on the failure path. Error values are literals or
/// pre-built strings, so a byte the gate counts comes from the library and not from the call site.
/// </summary>
public class ConstructionAllocationTests
{
    private const int Iterations = 1000;
    private const string Err = "err";

    private static int _sink;
    private static string? _sinkText;
    private static bool _sinkFlag;

    private static readonly Result<int, string> OkResult = Result<int, string>.Success(42);
    private static readonly Result<int, string> FailedResult = Result<int, string>.Failure(Err);
    private static readonly Result<int> OkSingle = Result<int>.Success(42);
    private static readonly Result<int> FailedSingle = Result<int>.Failure(Err);
    private static readonly UnitResult<string> OkUnit = UnitResult<string>.Success();
    private static readonly UnitResult<string> FailedUnit = UnitResult<string>.Failure(Err);
    private static readonly Result OkPlain = Result.Success();
    private static readonly Result FailedPlain = Result.Failure(Err);
    private static readonly Maybe<int> SomeInt = Maybe<int>.Some(42);
    private static readonly Maybe<string> SomeText = Maybe<string>.Some("x");

    [Fact]
    public void ResultTE_ConstructAndConsume_IsZeroAlloc()
    {
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result<int, string>.Success(42), "Result<T,E>.Success");
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result<int, string>.Failure(Err), "Result<T,E>.Failure");
        AllocationGate.AssertBudget(0, Iterations, () => { Result<int, string> r = 42; _ = r; }, "Result<T,E> implicit from value");
        AllocationGate.AssertBudget(0, Iterations, () => { Result<int, string> r = Err; _ = r; }, "Result<T,E> implicit from error");
        AllocationGate.AssertBudget(0, Iterations, () => _sink = OkResult.IsSuccess ? OkResult.Value : -1, "Result<T,E> consume (success)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkText = FailedResult.IsFailure ? FailedResult.Error : null, "Result<T,E> consume (failure)");
    }

    [Fact]
    public void ResultT_ConstructAndConsume_IsZeroAlloc()
    {
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result<int>.Success(42), "Result<T>.Success");
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result<int>.Failure(Err), "Result<T>.Failure");
        AllocationGate.AssertBudget(0, Iterations, () => { Result<int> r = 42; _ = r; }, "Result<T> implicit from value");
        AllocationGate.AssertBudget(0, Iterations, () => { Result<int> r = Err; _ = r; }, "Result<T> implicit from error");
        AllocationGate.AssertBudget(0, Iterations, () => _sink = OkSingle.IsSuccess ? OkSingle.Value : -1, "Result<T> consume (success)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkText = FailedSingle.IsFailure ? FailedSingle.Error : null, "Result<T> consume (failure)");
    }

    [Fact]
    public void UnitResult_ConstructAndConsume_IsZeroAlloc()
    {
        AllocationGate.AssertBudget(0, Iterations, () => _ = UnitResult<string>.Success(), "UnitResult<E>.Success");
        AllocationGate.AssertBudget(0, Iterations, () => _ = UnitResult<string>.Failure(Err), "UnitResult<E>.Failure");
        AllocationGate.AssertBudget(0, Iterations, () => { UnitResult<string> r = Err; _ = r; }, "UnitResult<E> implicit from error");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkFlag = OkUnit.IsSuccess, "UnitResult<E> consume (success)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkText = FailedUnit.IsFailure ? FailedUnit.Error : null, "UnitResult<E> consume (failure)");
    }

    [Fact]
    public void PlainResult_ConstructAndConsume_IsZeroAlloc()
    {
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result.Success(), "Result.Success");
        AllocationGate.AssertBudget(0, Iterations, () => _ = Result.Failure(Err), "Result.Failure");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkFlag = OkPlain.IsSuccess, "Result consume (success)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkText = FailedPlain.IsFailure ? FailedPlain.Error : null, "Result consume (failure)");
    }

    [Fact]
    public void Maybe_ConstructAndConsume_IsZeroAlloc()
    {
        AllocationGate.AssertBudget(0, Iterations, () => _ = Maybe<int>.Some(42), "Maybe<int>.Some");
        AllocationGate.AssertBudget(0, Iterations, () => _ = Maybe<string>.Some("x"), "Maybe<string>.Some");
        AllocationGate.AssertBudget(0, Iterations, () => _ = Maybe<int>.None, "Maybe<int>.None");
        AllocationGate.AssertBudget(0, Iterations, () => { Maybe<int> m = 42; _ = m; }, "Maybe<T> implicit from value");
        AllocationGate.AssertBudget(0, Iterations, () => _sink = SomeInt.HasValue ? SomeInt.Value : -1, "Maybe<int> consume (some)");
        AllocationGate.AssertBudget(0, Iterations, () => _sink = Maybe<int>.None.GetValueOrDefault(-1), "Maybe<int>.GetValueOrDefault (none)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkText = SomeText.HasValue ? SomeText.Value : null, "Maybe<string> consume (some)");
        AllocationGate.AssertBudget(0, Iterations, () => _sinkFlag = Maybe<int>.None.HasNoValue, "Maybe<int> consume (none)");
    }

    [Fact]
    public void MixedHotLoop_IsZeroAlloc()
    {
        // The shape the README and docs/performance.md publish: 100 calls, one in three fails.
        AllocationGate.AssertBudget(0, Iterations, () =>
        {
            var total = 0;
            for (var i = 0; i < 100; i++)
            {
                var r = Divide(10, i % 3);
                total += r.IsSuccess ? r.Value : -1;
            }
            _sink = total;
        }, "hot loop, 1-in-3 failing");
    }

    private static Result<int, string> Divide(int n, int d) =>
        d == 0 ? Result<int, string>.Failure("div by zero") : Result<int, string>.Success(n / d);
}
