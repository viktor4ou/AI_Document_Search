using AI_Document_Search.Models;

namespace AI_Document_Search.Services;

public sealed class DocumentExtractionService(OcrService ocr)
{
    public async Task<ExtractionResult> ExtractAsync(IReadOnlyList<string> paths, CancellationToken token = default)
    {
        var documents = new ExtractedDocument?[paths.Count];
        var failures = new ExtractionFailure?[paths.Count];
        var options = new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = token };

        await Parallel.ForEachAsync(Enumerable.Range(0, paths.Count), options, async (i, ct) =>
        {
            var path = paths[i];
            try
            {
                documents[i] = Path.GetExtension(path).ToLowerInvariant() switch
                {
                    ".txt" => new ExtractedDocument(path, await File.ReadAllTextAsync(path, ct)),
                    ".pdf" => await ocr.ExtractPdfAsync(path, ct),
                    _ => throw new NotSupportedException("Поддържат се само TXT и PDF файлове.")
                };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
                NotSupportedException or InvalidOperationException)
            {
                failures[i] = new ExtractionFailure(path, ex.Message);
            }
        });

        return new ExtractionResult(documents.OfType<ExtractedDocument>().ToArray(),
            failures.OfType<ExtractionFailure>().ToArray());
    }
}
