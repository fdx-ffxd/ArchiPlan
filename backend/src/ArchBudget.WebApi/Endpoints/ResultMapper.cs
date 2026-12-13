using ArchBudget.Application.Common;

namespace ArchBudget.WebApi.Endpoints;

internal static class ResultMapper
{
    public static IResult ToHttpResult<T>(OperationResult<T> result, Func<T, IResult>? onSuccess = null)
    {
        if (result.IsSuccess && result.Value is not null)
        {
            return onSuccess is not null ? onSuccess(result.Value) : Results.Ok(result.Value);
        }

        var errorPayload = new { error = result.ErrorMessage ?? "Error inesperado en la operación." };

        return result.ErrorKind switch
        {
            OperationErrorKind.Validation => Results.BadRequest(errorPayload),
            OperationErrorKind.Unauthorized => Results.Json(errorPayload, statusCode: StatusCodes.Status401Unauthorized),
            OperationErrorKind.Forbidden => Results.Json(errorPayload, statusCode: StatusCodes.Status403Forbidden),
            OperationErrorKind.NotFound => Results.NotFound(errorPayload),
            OperationErrorKind.Conflict => Results.Conflict(errorPayload),
            _ => Results.Json(errorPayload, statusCode: StatusCodes.Status500InternalServerError)
        };
    }
}
