namespace AI_Document_Search.Models;

public sealed record SearchResult(int DegreeOfParallelism, long[] MatchesByDocument, TimeSpan Elapsed)
{
    public long TotalMatches => MatchesByDocument.Sum();
}
