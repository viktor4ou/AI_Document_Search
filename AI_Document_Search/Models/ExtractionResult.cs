namespace AI_Document_Search.Models;

public sealed record ExtractionResult(ExtractedDocument[] Documents, ExtractionFailure[] Failures);
