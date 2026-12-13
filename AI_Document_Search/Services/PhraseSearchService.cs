using AI_Document_Search.Models;
using System.Diagnostics;
using System.Text.RegularExpressions;

namespace AI_Document_Search.Services;

public sealed partial class PhraseSearchService
{
    private const int BlockSize = 262_144;
    private readonly string[] _texts;

    public PhraseSearchService(IReadOnlyList<ExtractedDocument> documents, CancellationToken token = default)
    {
        _texts = new string[documents.Count];

        for (int i = 0; i < documents.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            _texts[i] = Normalize(documents[i].Text);
        }
    }

    public SearchResult[] Search(string phrase, IReadOnlyList<int> degrees, CancellationToken token = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phrase);

        if (degrees.Count == 0 || degrees.Any(degree => degree < 1))
            throw new ArgumentException("Изберете поне една положителна степен на паралелизъм.", nameof(degrees));

        token.ThrowIfCancellationRequested();

        phrase = Normalize(phrase);

        var blocks = CreateBlocks(phrase.Length, token);

        return degrees.Select(degree => Run(phrase, blocks, degree, token)).ToArray();
    }

    private List<SearchBlock> CreateBlocks(int phraseLength, CancellationToken token)
    {
        var blocks = new List<SearchBlock>();
        for (int i = 0; i < _texts.Length; i++)
        {
            token.ThrowIfCancellationRequested();
            int starts = _texts[i].Length - phraseLength + 1;
            for (int start = 0; start < starts;)
            {
                int count = Math.Min(BlockSize, starts - start);
                blocks.Add(new SearchBlock(i, start, count));
                start += count;
            }
        }
        return blocks;
    }

    private SearchResult Run(string phrase, List<SearchBlock> blocks, int degree, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var timer = Stopwatch.StartNew();

        var partialCounts = new int[blocks.Count];

        void SearchBlockAt(int index)
        {
            var block = blocks[index];
            partialCounts[index] = CountMatches(_texts[block.DocumentIndex], phrase, block, token);
        }

        if (degree == 1)
        {
            for (int i = 0; i < blocks.Count; i++)
                SearchBlockAt(i);
        }
        else
        {
            var options = new ParallelOptions { MaxDegreeOfParallelism = degree, CancellationToken = token };
            Parallel.For(0, blocks.Count, options, SearchBlockAt);
        }

        var counts = new long[_texts.Length];

        for (int i = 0; i < blocks.Count; i++)
            counts[blocks[i].DocumentIndex] += partialCounts[i];

        token.ThrowIfCancellationRequested();
        timer.Stop();

        return new SearchResult(degree, counts, timer.Elapsed);
    }

    private static int CountMatches(string text, string phrase, SearchBlock block, CancellationToken token)
    {
        int position = block.Start;
        int end = position + block.StartCount;
        // The extra characters complete matches starting in this block, including its last position.
        int readEnd = end + (phrase.Length - 1);
        int count = 0;
        while (position < end)
        {
            token.ThrowIfCancellationRequested();
            int offset = text.AsSpan(position, readEnd - position).IndexOf(phrase, StringComparison.OrdinalIgnoreCase);
            if (offset < 0)
                break;

            count++;
            position += offset + 1;
        }
        return count;
    }

    private static string Normalize(string text) => Whitespace().Replace(text, " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
