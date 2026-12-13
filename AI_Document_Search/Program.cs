using AI_Document_Search.Services;
using AI_Document_Search.UserInterface;
using System.Diagnostics;
using System.Text;

namespace AI_Document_Search;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;
        WindowsFormsSynchronizationContext.AutoInstall = false;

        var files = DocumentSelection.Select(args);
        SearchConsole.PrintSelection(files);

        if (files.Length == 0)
            return args.Length == 0 ? 0 : 1;

        using var cancellation = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = !cancellation.IsCancellationRequested;
            cancellation.Cancel();
        };
        Console.CancelKeyPress += onCancel;
        try
        {
            return RunAsync(files, cancellation.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Console.Error.WriteLine("Операцията е прекратена.");
            return 130;
        }
        finally
        {
            Console.CancelKeyPress -= onCancel;
        }
    }

    private static async Task<int> RunAsync(string[] files, CancellationToken token)
    {
        var phrase = SearchConsole.ReadPhrase();
        if (phrase is null)
            return 0;

        var degrees = SearchConsole.ReadDegrees();
        if (degrees.Length == 0)
            return 0;

        using var ocr = new OcrService();

        var extractor = new DocumentExtractionService(ocr);

        SearchConsole.PrintExtractionStart();

        var timer = Stopwatch.StartNew();

        var batch = await extractor.ExtractAsync(files, token);

        timer.Stop();

        SearchConsole.PrintExtraction(batch, timer.Elapsed);

        if (batch.Documents.Length == 0)
            return 1;

        var search = new PhraseSearchService(batch.Documents, token);

        while (phrase is not null && degrees.Length > 0)
        {
            var results = search.Search(phrase, degrees, token);

            SearchConsole.PrintResults(batch.Documents, results);

            phrase = SearchConsole.ReadPhrase();

            if (phrase is not null)
                degrees = SearchConsole.ReadDegrees();
        }
        return batch.Failures.Length > 0 ? 1 : 0;
    }
}
