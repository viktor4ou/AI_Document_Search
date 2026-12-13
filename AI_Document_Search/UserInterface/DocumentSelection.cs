namespace AI_Document_Search.UserInterface;

internal static class DocumentSelection
{
    public static string[] Select(string[] paths)
    {
        if (paths.Length == 0)
            paths = Browse();

        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void AddFile(string path)
        {
            if (seen.Add(path))
                files.Add(path);
        }

        foreach (var path in paths)
        {
            try
            {
                var fullPath = Path.GetFullPath(path);
                if (Directory.Exists(fullPath))
                {
                    foreach (var file in Directory.EnumerateFiles(fullPath).Where(IsSupported).Order(StringComparer.OrdinalIgnoreCase))
                        AddFile(file);
                }
                else if (IsSupported(fullPath))
                {
                    AddFile(fullPath);
                }
                else
                {
                    Console.Error.WriteLine($"Пропуснат път (изберете TXT, PDF или съществуваща папка): {path}");
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                Console.Error.WriteLine($"Неуспешен избор на '{path}': {ex.Message}");
            }
        }
        return files.ToArray();
    }

    private static bool IsSupported(string path) => Path.GetExtension(path).ToLowerInvariant() is ".txt" or ".pdf";

    private static string[] Browse()
    {
        var choice = SearchConsole.ReadMenuChoice("Избор на документи",
            ("1", "Избери файлове"),
            ("2", "Избери папка"),
            ("0", "Изход"));
        switch (choice)
        {
            case "1":
                using (var dialog = new OpenFileDialog
                {
                    Filter = "Документи (*.txt, *.pdf)|*.txt;*.pdf",
                    Multiselect = true,
                    Title = "Изберете документи за търсене"
                })
                {
                    return dialog.ShowDialog() == DialogResult.OK ? dialog.FileNames : [];
                }
            case "2":
                using (var dialog = new FolderBrowserDialog { Description = "Изберете папка с документи" })
                {
                    return dialog.ShowDialog() == DialogResult.OK ? [dialog.SelectedPath] : [];
                }
            default:
                return [];
        }
    }
}
