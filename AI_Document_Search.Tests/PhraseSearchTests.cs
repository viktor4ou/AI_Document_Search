using AI_Document_Search.Models;
using AI_Document_Search.Services;
using Xunit;

namespace AI_Document_Search.Tests;

public sealed class PhraseSearchTests
{
    [Fact]
    public void OverlappingMatchesOnBlockEdgesAreCountedOnce()
    {
        const int blockSize = 262_144;
        var text = new string('x', blockSize - 2) + "АаАаА" + new string('x', blockSize) + "ааа";
        var search = new PhraseSearchService([
            new ExtractedDocument("first", text),
            new ExtractedDocument("second", "аа"),
            new ExtractedDocument("third", "а"),
            new ExtractedDocument("empty", "")
        ]);

        foreach (var result in search.Search("ааа", [1, 2, 4, 8]))
        {
            Assert.Equal(new long[] { 4, 0, 0, 0 }, result.MatchesByDocument);
            Assert.Equal(4L, result.TotalMatches);
        }
    }

    [Fact]
    public void PhraseCanSpanMoreThanOneBlock()
    {
        const int blockSize = 262_144;
        var phrase = new string('b', blockSize + 1);
        var search = new PhraseSearchService([
            new ExtractedDocument("long", new string('x', blockSize - 1) + phrase + "b")
        ]);

        foreach (var result in search.Search(phrase, [1, 4]))
            Assert.Equal(2L, result.TotalMatches);
    }

    [Fact]
    public void QueriesReuseDocumentsAndNormalizeWhitespaceOnBothSides()
    {
        var search = new PhraseSearchService([
            new ExtractedDocument("first", "ДОБЪР\r\n\tден"),
            new ExtractedDocument("second", "добър"),
            new ExtractedDocument("third", "ден")
        ]);

        foreach (var result in search.Search("добър  \tДЕН", [1, 3]))
            Assert.Equal(new long[] { 1, 0, 0 }, result.MatchesByDocument);
        foreach (var result in search.Search("ден", [1, 3]))
            Assert.Equal(new long[] { 1, 0, 1 }, result.MatchesByDocument);
        Assert.All(search.Search("липсва", [1, 3]), result => Assert.Equal(0L, result.TotalMatches));
    }

    [Fact]
    public void CancelledSearchDoesNotReturnPartialResults()
    {
        var search = new PhraseSearchService([new ExtractedDocument("first", "а")]);
        Assert.Throws<OperationCanceledException>(() => search.Search("а", [4], new CancellationToken(true)));
    }
}
