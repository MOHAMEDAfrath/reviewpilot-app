using System.Diagnostics;
using Microsoft.Extensions.AI;

namespace ReviewPilot.Eval;

/// <summary>
/// Wraps another IChatClient and adds up tokens and time, including retries.
/// The decorator pattern, like a DelegatingHandler in an HttpClient pipeline:
/// it passes every call through and only watches.
/// </summary>
public sealed class CountingChatClient(IChatClient inner) : DelegatingChatClient(inner)
{
    public long InputTokens { get; private set; }
    public long OutputTokens { get; private set; }
    public double Seconds { get; private set; }

    public override async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var timer = Stopwatch.StartNew();
        try
        {
            var response = await base.GetResponseAsync(messages, options, cancellationToken);
            InputTokens += response.Usage?.InputTokenCount ?? 0;
            OutputTokens += response.Usage?.OutputTokenCount ?? 0;
            return response;
        }
        finally
        {
            Seconds += timer.Elapsed.TotalSeconds;
        }
    }

    public void Reset() => (InputTokens, OutputTokens, Seconds) = (0, 0, 0);
}
