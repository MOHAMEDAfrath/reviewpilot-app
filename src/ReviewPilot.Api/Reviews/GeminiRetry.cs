using System.ClientModel;
using Polly;
using Polly.Retry;

namespace ReviewPilot.Api.Reviews;

/// <summary>The retry rules for every Gemini call.</summary>
public static class GeminiRetry
{
    public static ResiliencePipeline Create(GeminiOptions options, ILogger logger) =>
        new ResiliencePipelineBuilder()
            // No answer in time: try once more only, because each timeout holds up the queue.
            // This comes first so it wraps the other retry: at most two timeouts per call.
            .AddRetry(new RetryStrategyOptions
            {
                ShouldHandle = new PredicateBuilder().Handle<TaskCanceledException>(),
                MaxRetryAttempts = 1,
                Delay = options.RetryDelay,
                OnRetry = args =>
                {
                    logger.LogWarning("Gemini did not answer in time; last try in {Delay}", args.RetryDelay);
                    return default;
                }
            })
            .AddRetry(new RetryStrategyOptions
            {
                // Only "too many requests" and "overloaded": other errors won't fix themselves.
                ShouldHandle = new PredicateBuilder()
                    .Handle<ClientResultException>(ex => ex.Status is 429 or 503),
                MaxRetryAttempts = 3,
                Delay = options.RetryDelay,
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                OnRetry = args =>
                {
                    logger.LogWarning("Gemini returned {Status}; retry {Attempt} in {Delay}",
                        (args.Outcome.Exception as ClientResultException)?.Status,
                        args.AttemptNumber + 1,
                        args.RetryDelay);
                    return default;
                }
            })
            .Build();

    /// <summary>
    /// An invisible space after "@" stops text from notifying GitHub users,
    /// for example if a diff tricks the model into mentioning someone.
    /// </summary>
    public static string DefuseMentions(string text) => text.Replace("@", "@\u200B");
}
