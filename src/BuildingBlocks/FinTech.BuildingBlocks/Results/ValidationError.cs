namespace FinTech.BuildingBlocks.Results;

/// <summary>
/// A validation failure that keeps every message, grouped by the property it belongs to.
/// </summary>
public sealed record ValidationError(IReadOnlyDictionary<string, string[]> Errors)
    : Error("Validation.Failed", "One or more validation errors occurred.", ErrorType.Validation);
