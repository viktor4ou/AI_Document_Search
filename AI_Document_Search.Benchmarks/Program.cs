using AI_Document_Search.Benchmarks;
using BenchmarkDotNet.Running;

#if DEBUG
Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.Error.WriteLine(
    """
    Benchmark-ът е компилиран в Debug. За измерване използвайте Release.

    Visual Studio: изберете Release и стартирайте с Ctrl+F5.
    PowerShell от папката на решението:
      dotnet run --project AI_Document_Search.Benchmarks -c Release -- --filter "*" --job Short
    """);
return 1;
#else
var summaries = BenchmarkSwitcher.FromTypes([typeof(PhraseSearchBenchmarks)])
    .Run(args.Length == 0 ? ["--filter", "*"] : args);
return summaries.Any(summary => summary.HasCriticalValidationErrors || summary.Reports.Any(report => !report.Success))
    ? 1 : 0;
#endif
