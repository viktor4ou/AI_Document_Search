using AI_Document_Search.Models;

namespace AI_Document_Search.UserInterface;

internal static class SearchConsole
{
    public static string? ReadMenuChoice(string title, params (string Key, string Label)[] options)
    {
        WriteHeading(title);
        foreach (var (key, label) in options)
            Console.WriteLine($"  {key}  {label}");

        while (true)
        {
            Console.Write("  Избор: ");
            var choice = Console.ReadLine()?.Trim();
            if (choice is null || options.Any(option => option.Key == choice))
                return choice;

            WriteLine("  Изберете номер от менюто.", ConsoleColor.Yellow);
        }
    }

    public static void PrintSelection(string[] files)
    {
        WriteHeading($"Избрани файлове ({files.Length})");
        if (files.Length == 0)
        {
            WriteLine("  Няма избрани файлове.", ConsoleColor.Yellow);
            return;
        }

        foreach (var label in GetFileLabels(files))
            Console.WriteLine($"  • {label}");
    }

    public static string? ReadPhrase()
    {
        WriteHeading("Търсене");
        while (true)
        {
            Console.Write("  Фраза (Enter за изход): ");
            var phrase = Console.ReadLine();
            if (string.IsNullOrEmpty(phrase))
                return null;
            if (!string.IsNullOrWhiteSpace(phrase))
                return phrase;
            WriteLine("  Въведете фраза с поне един непразен символ.", ConsoleColor.Yellow);
        }
    }

    public static int[] ReadDegrees()
    {
        int defaultDegree = Math.Max(2, Environment.ProcessorCount);
        var choice = ReadMenuChoice("Режим на търсене",
            ("1", "Последователен"),
            ("2", "Паралелен"),
            ("3", "Сравнение"));
        return choice switch
        {
            "1" => [1],
            "2" => ReadParallelDegrees([defaultDegree], compare: false),
            "3" => ReadParallelDegrees([2, defaultDegree], compare: true),
            _ => []
        };
    }

    private static int[] ReadParallelDegrees(int[] defaults, bool compare)
    {
        string suggested = string.Join(", ", defaults.Distinct());
        while (true)
        {
            Console.Write(compare
                ? $"  Степени, разделени със запетая [{suggested}]: "
                : $"  Максимална степен на паралелизъм [{suggested}]: ");
            var input = Console.ReadLine();
            if (input is null)
                return [];
            var values = (string.IsNullOrWhiteSpace(input) ? suggested : input).Split(',');
            var degrees = new List<int>();
            foreach (var value in values)
            {
                if (!int.TryParse(value, out int degree) || degree < 1)
                    break;
                degrees.Add(degree);
            }
            if (degrees.Count == values.Length && (compare ? degrees.Any(d => d > 1) : degrees.Count == 1))
                return compare ? degrees.Prepend(1).Distinct().ToArray() : degrees.ToArray();

            WriteLine(compare
                ? "  Въведете цели положителни числа с поне една степен над 1."
                : "  Въведете едно цяло положително число.", ConsoleColor.Yellow);
        }
    }

    public static void PrintExtractionStart()
    {
        WriteHeading("Извличане на текст");
        Console.WriteLine("  Обработка на избраните файлове…");
    }

    public static void PrintExtraction(ExtractionResult batch, TimeSpan elapsed)
    {
        Console.WriteLine($"  Време: {elapsed.TotalMilliseconds:F3} ms");
        WriteLine($"  Прочетени файлове: {batch.Documents.Length}",
            batch.Documents.Length > 0 ? ConsoleColor.Green : ConsoleColor.Yellow);

        foreach (var failure in batch.Failures)
        {
            WriteLine($"  Неуспешен: {failure.FilePath}", ConsoleColor.Red, error: true);
            Console.Error.WriteLine($"    {failure.Message}");
        }
    }

    public static void PrintResults(ExtractedDocument[] documents, SearchResult[] results)
    {
        WriteHeading("Резултати от търсенето");

        var baseline = results[0];
        if (results.Length == 1)
        {
            var mode = baseline.DegreeOfParallelism == 1 ? "Последователно" : "Паралелно";
            Console.WriteLine($"  {mode} · Степен {baseline.DegreeOfParallelism} · {baseline.Elapsed.TotalMilliseconds:F3} ms");
        }
        else
        {
            WriteLine($"  {"Степен",8}  {"Време (ms)",12}  {"Ускорение",10}  {"Съвпадат",9}", ConsoleColor.Cyan);
            Console.WriteLine($"  {baseline.DegreeOfParallelism,8}  {baseline.Elapsed.TotalMilliseconds,12:F3}  {"—",10}  {"база",9}");
        }

        bool allMatch = true;
        foreach (var result in results.AsSpan(1))
        {
            bool matches = baseline.MatchesByDocument.SequenceEqual(result.MatchesByDocument);
            allMatch &= matches;
            string speedup = result.Elapsed.Ticks == 0 ? "—" : $"{baseline.Elapsed / result.Elapsed:F2}×";
            var comparison = matches ? "да" : "не";
            WriteLine($"  {result.DegreeOfParallelism,8}  {result.Elapsed.TotalMilliseconds,12:F3}  {speedup,10}  {comparison,9}",
                matches ? ConsoleColor.Green : ConsoleColor.Red);
        }

        var labels = GetFileLabels(documents.Select(document => document.FilePath).ToArray());
        if (allMatch)
        {
            PrintMatches(labels, baseline);
        }
        else
        {
            foreach (var result in results)
            {
                WriteHeading($"Степен {result.DegreeOfParallelism}");
                PrintMatches(labels, result);
            }
        }
    }

    private static string[] GetFileLabels(string[] paths)
    {
        var filesByName = paths.ToLookup(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase);
        return paths.Select(path =>
        {
            var name = Path.GetFileName(path);
            return filesByName[name].Count() > 1 ? path : name;
        }).ToArray();
    }

    private static void PrintMatches(string[] labels, SearchResult result)
    {
        Console.WriteLine();
        const string countHeading = "Съвпадения";
        long total = result.TotalMatches;
        int width = Math.Max(countHeading.Length, total.ToString("N0").Length);
        WriteLine($"  {countHeading.PadLeft(width)}  Файл", ConsoleColor.Cyan);
        for (int i = 0; i < labels.Length; i++)
        {
            long count = result.MatchesByDocument[i];
            string row = $"  {count.ToString("N0").PadLeft(width)}  {labels[i]}";
            if (count > 0)
                WriteLine(row, ConsoleColor.Green);
            else
                Console.WriteLine(row);
        }

        WriteLine($"  {total.ToString("N0").PadLeft(width)}  Общо",
            total > 0 ? ConsoleColor.Green : ConsoleColor.Yellow);
    }

    private static void WriteHeading(string text)
    {
        Console.WriteLine();
        WriteLine(text, ConsoleColor.Cyan);
    }

    private static void WriteLine(string text, ConsoleColor color, bool error = false)
    {
        var output = error ? Console.Error : Console.Out;
        if (error ? Console.IsErrorRedirected : Console.IsOutputRedirected)
        {
            output.WriteLine(text);
            return;
        }

        var previousColor = Console.ForegroundColor;
        try
        {
            Console.ForegroundColor = color;
            output.WriteLine(text);
        }
        finally
        {
            Console.ForegroundColor = previousColor;
        }
    }
}
