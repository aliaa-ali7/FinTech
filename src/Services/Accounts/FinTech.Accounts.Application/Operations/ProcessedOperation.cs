using FinTech.BuildingBlocks.Results;

namespace FinTech.Accounts.Application.Operations;

/// <summary>
/// Remembers the result of an operation. It is saved in the same database transaction as the balance
/// change, so an operation is either applied and remembered, or neither.
/// </summary>
public sealed class ProcessedOperation
{
    public ProcessedOperation(Guid operationId, string fingerprint, Result result, DateTime processedAtUtc)
    {
        OperationId = operationId;
        Fingerprint = fingerprint;
        ProcessedAtUtc = processedAtUtc;

        if (result.IsFailure)
        {
            ErrorCode = result.Error.Code;
            ErrorMessage = result.Error.Message;
            ErrorType = result.Error.Type;
        }
    }

    // For EF Core.
    private ProcessedOperation() => Fingerprint = string.Empty;

    public Guid OperationId { get; private init; }

    /// <summary>What was asked for, to notice an id that is reused for something else.</summary>
    public string Fingerprint { get; private init; }

    public string? ErrorCode { get; private init; }

    public string? ErrorMessage { get; private init; }

    public ErrorType? ErrorType { get; private init; }

    public DateTime ProcessedAtUtc { get; private init; }

    public Result ToResult() =>
        ErrorCode is null ? Result.Success() : new Error(ErrorCode, ErrorMessage!, ErrorType!.Value);
}
