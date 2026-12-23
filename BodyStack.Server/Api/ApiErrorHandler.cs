using System.Globalization;
using BodyStack.Server.Domain.Exceptions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace BodyStack.Server.Api;

/// <summary>
/// Answers every failure with problem details and a stable "code". Exception messages stay in the server's log.
/// </summary>
public sealed class ApiErrorHandler(IProblemDetailsService problemDetails, ILogger<ApiErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken cancellationToken)
    {
        var (status, code) = exception switch
        {
            ConnectionUnavailableException ex => (StatusCodes.Status409Conflict, ex.ErrorCode),
            MonthExportIncompleteException ex => (StatusCodes.Status409Conflict, ex.ErrorCode),
            ConnectionRejectedException ex => (StatusCodes.Status400BadRequest, ex.ErrorCode),
            WeightsUnreadableException ex => (StatusCodes.Status400BadRequest, ex.ErrorCode),
            WeightsInOtherUnitException ex => (StatusCodes.Status400BadRequest, ex.ErrorCode),
            GpxRefusedException { ErrorCode: GpxRefusedException.TooLarge } ex => (StatusCodes.Status413PayloadTooLarge, ex.ErrorCode),
            GpxRefusedException ex => (StatusCodes.Status400BadRequest, ex.ErrorCode),
            TooManyRacesException ex => (StatusCodes.Status409Conflict, ex.ErrorCode),
            RaceNotFoundException ex => (StatusCodes.Status404NotFound, ex.ErrorCode),
            DemoReadOnlyException ex => (StatusCodes.Status403Forbidden, ex.ErrorCode),
            LimitReachedException ex => (StatusCodes.Status429TooManyRequests, ex.ErrorCode),
            DomainException ex => (StatusCodes.Status502BadGateway, ex.ErrorCode),
            AntiforgeryValidationException => (StatusCodes.Status400BadRequest, "invalid_csrf_token"),
            BadHttpRequestException { StatusCode: StatusCodes.Status401Unauthorized } => (StatusCodes.Status401Unauthorized, "not_signed_in"),
            BadHttpRequestException ex => (ex.StatusCode, "invalid_request"),
            _ => (StatusCodes.Status500InternalServerError, "unexpected"),
        };

        if (status >= StatusCodes.Status500InternalServerError)
        {
            logger.LogError(exception, "Request failed with {Code}", code);
        }

        var problem = new ProblemDetails { Status = status, Extensions = { ["code"] = code } };
        switch (exception)
        {
            case ConnectionUnavailableException ex:
                problem.Extensions["service"] = ex.Service;
                break;
            case MonthExportIncompleteException ex:
                problem.Extensions["missingDays"] = ex.MissingDays;
                break;
            case LimitReachedException ex:
                http.Response.Headers.RetryAfter = Math.Ceiling(ex.RetryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                break;
        }

        http.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext { HttpContext = http, ProblemDetails = problem });
    }
}
