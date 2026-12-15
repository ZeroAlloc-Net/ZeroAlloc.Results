using BenchmarkDotNet.Attributes;
using CSharpFunctionalExtensions;
using ZeroAlloc.Results.Extensions;
using ZA = ZeroAlloc.Results;
using CfeResult = CSharpFunctionalExtensions.Result;
using CfeResultT = CSharpFunctionalExtensions.Result<int, string>;
using CfeResultStr = CSharpFunctionalExtensions.Result<string, string>;

namespace ZeroAlloc.Results.Tests.Benchmarks;

/// <summary>
/// Head-to-head comparison: ZeroAlloc.Results vs CSharpFunctionalExtensions, per category against a
/// hand-written baseline (a plain struct with a bool and a value, and no library). The Plain_* row is
/// the only baseline of its category, so each Ratio column reads against it and can be reproduced
/// from this class. ZA_* benchmarks show Allocated = "-"; CFE_* benchmarks show heap allocation cost.
/// </summary>
[MemoryDiagnoser]
[SimpleJob]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class CfeComparisonBenchmarks
{
    // The hand-written baseline: what the code would look like with no result library.
    public readonly struct Plain<T>(bool ok, T value, string? error)
    {
        public readonly bool Ok = ok;
        public readonly T Value = value;
        public readonly string? Error = error;
    }

    // ── Create Success ────────────────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Create_Success")]
    public Plain<int> Plain_Create_Success() => new(true, 42, null);

    [Benchmark, BenchmarkCategory("Create_Success")]
    public ZA.Result<int, string> ZA_Create_Success() =>
        ZA.Result<int, string>.Success(42);

    [Benchmark, BenchmarkCategory("Create_Success")]
    public CfeResultT CFE_Create_Success() =>
        CfeResult.Success<int, string>(42);

    // ── Create Failure ────────────────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Create_Failure")]
    public Plain<int> Plain_Create_Failure() => new(false, 0, "error");

    [Benchmark, BenchmarkCategory("Create_Failure")]
    public ZA.Result<int, string> ZA_Create_Failure() =>
        ZA.Result<int, string>.Failure("error");

    [Benchmark, BenchmarkCategory("Create_Failure")]
    public CfeResultT CFE_Create_Failure() =>
        CfeResult.Failure<int, string>("error");

    // ── Map ───────────────────────────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Map")]
    public Plain<int> Plain_Map()
    {
        var r = new Plain<int>(true, 5, null);
        return r.Ok ? new Plain<int>(true, r.Value * 2, null) : r;
    }

    [Benchmark, BenchmarkCategory("Map")]
    public ZA.Result<int, string> ZA_Map() =>
        ZA.Result<int, string>.Success(5).Map(x => x * 2);

    [Benchmark, BenchmarkCategory("Map")]
    public CfeResultT CFE_Map() =>
        CfeResult.Success<int, string>(5).Map(x => x * 2);

    // ── Bind ──────────────────────────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Bind")]
    public Plain<string> Plain_Bind()
    {
        var r = new Plain<int>(true, 5, null);
        return r.Ok
            ? new Plain<string>(true, r.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), null)
            : new Plain<string>(false, string.Empty, r.Error);
    }

    [Benchmark, BenchmarkCategory("Bind")]
    public ZA.Result<string, string> ZA_Bind() =>
        ZA.Result<int, string>.Success(5)
            .Bind(x => ZA.Result<string, string>.Success(x.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    [Benchmark, BenchmarkCategory("Bind")]
    public CfeResultStr CFE_Bind() =>
        CfeResult.Success<int, string>(5)
            .Bind(x => CfeResult.Success<string, string>(x.ToString(System.Globalization.CultureInfo.InvariantCulture)));

    // ── Match ─────────────────────────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Match")]
    public int Plain_Match()
    {
        var r = new Plain<int>(true, 42, null);
        return r.Ok ? r.Value : -1;
    }

    [Benchmark, BenchmarkCategory("Match")]
    public int ZA_Match() =>
        ZA.Result<int, string>.Success(42).Match(v => v, _ => -1);

    [Benchmark, BenchmarkCategory("Match")]
    public int CFE_Match() =>
        CfeResult.Success<int, string>(42).Match(v => v, _ => -1);

    // ── Chain (Map + Bind + Match) ────────────────────────────────────────

    [Benchmark(Baseline = true), BenchmarkCategory("Chain")]
    public int Plain_Chain()
    {
        var r = new Plain<int>(true, 5, null);
        if (!r.Ok)
            return -1;
        return (r.Value * 2).ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
    }

    [Benchmark, BenchmarkCategory("Chain")]
    public int ZA_Chain() =>
        ZA.Result<int, string>.Success(5)
            .Map(x => x * 2)
            .Bind(x => ZA.Result<string, string>.Success(x.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Match(s => s.Length, _ => -1);

    [Benchmark, BenchmarkCategory("Chain")]
    public int CFE_Chain() =>
        CfeResult.Success<int, string>(5)
            .Map(x => x * 2)
            .Bind(x => CfeResult.Success<string, string>(x.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            .Match(s => s.Length, _ => -1);
}
