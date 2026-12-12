using System.Reflection;
using Evidentia.Common.Application.Exceptions;
using Evidentia.Common.Application.Messaging;
using Evidentia.Common.Domain;
using Evidentia.Common.Infrastructure.Logging;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Context;
using Wolverine;

namespace Evidentia.Common.Infrastructure.Messaging;

// The single pipeline every command and query goes through - there are no separate pipeline
// behaviors. In order: logging scope (Module), FluentValidation (fails without invoking the
// handler), the Wolverine handler (inline, IMessageBus.InvokeAsync), and failure diagnostics
// (error code/type/parameters + redacted request body). New cross-cutting concerns go here.
internal sealed partial class Sender(
    IMessageBus bus,
    IServiceProvider serviceProvider,
    IHttpContextAccessor httpContextAccessor,
    ILogger<Sender> logger)
    : ISender
{
    public Task<Result> Send(ICommand command, CancellationToken cancellationToken = default) =>
        ExecuteAsync<Result>(command, cancellationToken);

    public Task<Result<TResponse>> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) =>
        ExecuteAsync<Result<TResponse>>(command, cancellationToken);

    public Task<Result<TResponse>> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) =>
        ExecuteAsync<Result<TResponse>>(query, cancellationToken);

    private async Task<TResponse> ExecuteAsync<TResponse>(object request, CancellationToken cancellationToken)
        where TResponse : Result
    {
        Type requestType = request.GetType();
        string requestName = requestType.Name;

        using IDisposable moduleProperty = LogContext.PushProperty("Module", GetModuleName(requestType));
        LogProcessingRequest(logger, requestName);

        TResponse? result = await ValidateAsync<TResponse>(request, cancellationToken);

        if (result is null)
        {
            try
            {
                result = await bus.InvokeAsync<TResponse>(request, cancellationToken);
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Unhandled exception for {RequestName}", requestName);
                throw new EvidentiaException(requestName, innerException: exception);
            }
        }

        if (result.IsSuccess)
        {
            LogCompletedRequest(logger, requestName);
        }
        else
        {
            await LogFailureAsync(requestName, result.Error);
        }

        return result;
    }

    private async Task LogFailureAsync(string requestName, Error error)
    {
        using IDisposable codeProperty = LogContext.PushProperty("ErrorCode", error.Code);
        using IDisposable typeProperty = LogContext.PushProperty("ErrorType", error.Type.ToString());
        using IDisposable parametersProperty = LogContext.PushProperty("ErrorParameters", error.Parameters, destructureObjects: true);

        // Null outside an HTTP request (e.g. a Wolverine message handler calling ISender).
        HttpContext? httpContext = httpContextAccessor.HttpContext;

        if (httpContext is null)
        {
            logger.LogWarning("Completed request {RequestName} with error {ErrorCode}", requestName, error.Code);
            return;
        }

        string body = await RequestBodyReader.ReadRedactedAsync(httpContext.Request);

        using IDisposable methodProperty = LogContext.PushProperty("RequestMethod", httpContext.Request.Method);
        using IDisposable pathProperty = LogContext.PushProperty("RequestPath", $"{httpContext.Request.Path}{httpContext.Request.QueryString}");
        using IDisposable bodyProperty = LogContext.PushProperty("RequestBody", body);

        logger.LogWarning("Completed request {RequestName} with error {ErrorCode}", requestName, error.Code);
    }

    private async Task<TResponse?> ValidateAsync<TResponse>(object request, CancellationToken cancellationToken)
        where TResponse : Result
    {
        Type validatorType = typeof(IValidator<>).MakeGenericType(request.GetType());
        IValidator[] validators = serviceProvider.GetServices(validatorType).Cast<IValidator>().ToArray();

        if (validators.Length == 0)
        {
            return null;
        }

        var context = new ValidationContext<object>(request);

        ValidationResult[] validationResults = await Task.WhenAll(
            validators.Select(validator => validator.ValidateAsync(context, cancellationToken)));

        ValidationFailure[] validationFailures = validationResults
            .Where(validationResult => !validationResult.IsValid)
            .SelectMany(validationResult => validationResult.Errors)
            .ToArray();

        if (validationFailures.Length == 0)
        {
            return null;
        }

        // Only ErrorCode + CustomState (.WithErrorCode/.WithState) are read: the bilingual text
        // comes from ValidationErrorCatalog, so .WithMessage(...) has no effect on the response.
        var validationError = new ValidationError(
            validationFailures.Select(f => Error.Validation(f.ErrorCode, f.CustomState)).ToArray());

        if (typeof(TResponse).IsGenericType && typeof(TResponse).GetGenericTypeDefinition() == typeof(Result<>))
        {
            Type resultType = typeof(TResponse).GetGenericArguments()[0];
            MethodInfo failureMethod = typeof(Result<>)
                .MakeGenericType(resultType)
                .GetMethod(nameof(Result<object>.ValidationFailure))!;

            return (TResponse)failureMethod.Invoke(null, [validationError])!;
        }

        return (TResponse)Result.Failure(validationError);
    }

    // "Evidentia.Modules.Cases.Application.Cases.CreateCase.CreateCaseCommand" -> "Cases".
    private static string GetModuleName(Type requestType)
    {
        string[] segments = requestType.Namespace?.Split('.') ?? [];

        return segments.Length > 2 && segments[1] == "Modules" ? segments[2] : "Common";
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Processing request {RequestName}")]
    private static partial void LogProcessingRequest(ILogger logger, string requestName);

    [LoggerMessage(Level = LogLevel.Information, Message = "Completed request {RequestName}")]
    private static partial void LogCompletedRequest(ILogger logger, string requestName);
}
