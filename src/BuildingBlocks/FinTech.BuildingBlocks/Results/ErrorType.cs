namespace FinTech.BuildingBlocks.Results;

public enum ErrorType
{
    Failure = 0,
    Validation = 1,
    NotFound = 2,
    Conflict = 3,
    Unauthorized = 4,
    Forbidden = 5,

    /// <summary>A service we depend on did not answer, so the outcome is unknown.</summary>
    Unavailable = 6,
}
