namespace CampusPulse.Api.Contracts;

public sealed record SimulatedCanvasImportResponse(
    string Source,
    int ImportedCount,
    int SkippedCount);
