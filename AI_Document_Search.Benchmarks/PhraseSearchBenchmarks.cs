using AI_Document_Search.Models;
using AI_Document_Search.Services;
using BenchmarkDotNet.Attributes;

namespace AI_Document_Search.Benchmarks;

[MemoryDiagnoser]
public class PhraseSearchBenchmarks
{
    private const string Phrase = "parallel phrase search";
    private const string Sample = "Parallel phrase search scans cached documents. "
        + "The benchmark uses a fixed body of text so that every run receives the same input. "
        + "Workers process independent blocks, and their counts are combined for the final result. ";

    private static readonly int[] SequentialDegree = [1];
    private static readonly int[] TwoWorkers = [2];
    private static readonly int[] FourWorkers = [4];
    private static readonly int[] EightWorkers = [8];
    private PhraseSearchService _search = null!;

    [Params(32_768, 8_388_608)]
    public int Characters { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        var text = string.Create(Characters, Sample, static (destination, sample) =>
        {
            while (!destination.IsEmpty)
            {
                int count = Math.Min(destination.Length, sample.Length);
                sample.AsSpan(0, count).CopyTo(destination);
                destination = destination[count..];
            }
        });
        _search = new PhraseSearchService([new ExtractedDocument("benchmark.txt", text)]);

        long expected = 1 + (Characters - Phrase.Length) / Sample.Length;
        var results = _search.Search(Phrase, [1, 2, 4, 8]);
        if (results.Any(result => result.TotalMatches != expected))
            throw new InvalidOperationException($"Expected {expected} matches from each search mode.");
    }

    [Benchmark(Baseline = true)]
    public long Sequential() => Search(SequentialDegree);

    [Benchmark]
    public long Parallel2() => Search(TwoWorkers);

    [Benchmark]
    public long Parallel4() => Search(FourWorkers);

    [Benchmark]
    public long Parallel8() => Search(EightWorkers);

    private long Search(int[] degrees) => _search.Search(Phrase, degrees)[0].TotalMatches;
}
