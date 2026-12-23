using FinTech.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using HttpResults = Microsoft.AspNetCore.Http.Results;

namespace FinTech.BuildingBlocks.Web.ProblemMapping;

/// <summary>
/// The only place where business outcomes become HTTP responses.
/// </summary>
public static class ResultExtensions
{
    /// <summary>204 on success, ProblemDetails on failure.</summary>
    public static IResult ToHttpResult(this Result result) =>
        result.IsSuccess ? HttpResults.NoContent() : result.Error.ToProblem();

    /// <summary>200 with the value on success, ProblemDetails on failure.</summary>
    public static IResult ToHttpResult<TValue>(this Result<TValue> result) =>
        result.ToHttpResult(value => HttpResults.Ok(value));

    /// <summary>Custom success response (e.g. 201 Created), ProblemDetails on failure.</summary>
    public static IResult ToHttpResult<TValue>(this Result<TValue> result, Func<TValue, IResult> onSuccess) =>
        result.IsSuccess ? onSuccess(result.Value) : result.Error.ToProblem();

    private static IResult ToProblem(this Error error)
    {
        // A stable, machine-readable code: clients should not have to parse the message.
        var extensions = new Dictionary<string, object?> { ["errorCode"] = error.Code };
        var statusCode = ToStatusCode(error.Type);

        // Title and type are filled in by ASP.NET Core from the status code.
        return error is ValidationError validation
            ? HttpResults.ValidationProblem(
                validation.Errors.ToDictionary(), detail: error.Message, statusCode: statusCode, extensions: extensions)
            : HttpResults.Problem(detail: error.Message, statusCode: statusCode, extensions: extensions);
    }

    private static int ToStatusCode(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => StatusCodes.Status500InternalServerError,
    };
}
