using System.Net;
using Polly;
using Polly.Retry;

namespace BodyStack.Server.Infrastructure.Http;

/// <summary>Retries reads that failed for a passing reason. Never use it for signing in or refreshing tokens.</summary>
public static class RetryPolicy
{
    public static readonly ResiliencePipeline ForReads = new ResiliencePipelineBuilder()
        .AddRetry(new RetryStrategyOptions
        {
            ShouldHandle = new PredicateBuilder().Handle<HttpRequestException>(IsTemporary),
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Exponential,
        })
        .Build();

    private static bool IsTemporary(HttpRequestException exception)
        => exception.StatusCode is null
            or HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or >= HttpStatusCode.InternalServerError;
}
