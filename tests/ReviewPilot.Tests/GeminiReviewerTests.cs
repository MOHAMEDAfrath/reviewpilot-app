using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class GeminiReviewerTests
{
    private static readonly Finding Rethrow = new("src/Order.cs", 12, "CA2200", "Re-throwing changes stack information");

    private const string ValidReply = """
        {
          "summary": "Adds order saving. Low risk apart from one rethrow.",
          "comments": [
            { "path": "src/Order.cs", "line": 12, "ruleId": "CA2200",
              "body": "throw ex; resets the stack trace.", "suggestion": "throw;" }
          ]
        }
        """;

    private readonly List<ChatMessage[]> _calls = [];
    private readonly Queue<Func<ChatResponse>> _replies = [];
    private readonly GeminiReviewer _reviewer;

    public GeminiReviewerTests()
    {
        var chatClient = new Mock<IChatClient>();
        chatClient
            .Setup(c => c.GetResponseAsync(
                It.IsAny<IEnumerable<ChatMessage>>(), It.IsAny<ChatOptions?>(), It.IsAny<CancellationToken>()))
            .Returns((IEnumerable<ChatMessage> messages, ChatOptions? _, CancellationToken _) =>
            {
                _calls.Add(messages.ToArray());
                try { return Task.FromResult(_replies.Dequeue()()); }
                catch (Exception error) { return Task.FromException<ChatResponse>(error); }
            });

        _reviewer = new GeminiReviewer(
            chatClient.Object,
            Options.Create(new GeminiOptions { RetryDelay = TimeSpan.Zero }),
            NullLogger<GeminiReviewer>.Instance);
    }

    [Fact]
    public void Prompt_has_been_written()
    {
        string prompt = ReviewPrompt.Text;

        Assert.False(string.IsNullOrWhiteSpace(prompt));
    }

    [Fact]
    public async Task Sends_the_prompt_as_system_and_the_data_as_user()
    {
        _replies.Enqueue(() => Reply(ValidReply));

        await _reviewer.ReviewAsync("the diff", [Rethrow]);

        var messages = Assert.Single(_calls);
        Assert.Equal([ChatRole.System, ChatRole.User], messages.Select(m => m.Role));
        Assert.Equal(ReviewPrompt.Text, messages[0].Text);
        Assert.Equal(GeminiReviewer.BuildUserMessage("the diff", [Rethrow]), messages[1].Text);
    }

    [Fact]
    public void User_message_wraps_findings_and_diff_in_tags()
    {
        var message = GeminiReviewer.BuildUserMessage("+throw ex;", [Rethrow]);

        Assert.Contains("<findings>", message);
        Assert.Contains("\"ruleId\":\"CA2200\"", message);
        Assert.Contains("<diff>\n+throw ex;\n</diff>", message.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Turns_a_valid_reply_into_a_review()
    {
        _replies.Enqueue(() => Reply(ValidReply));

        var review = (await _reviewer.ReviewAsync("the diff", [Rethrow])).Result;

        Assert.Equal("Adds order saving. Low risk apart from one rethrow.", review.Summary);
        var comment = Assert.Single(review.Comments);
        Assert.Equal(new ReviewComment("src/Order.cs", 12, "CA2200", "throw ex; resets the stack trace.", "throw;"), comment);
    }

    [Fact]
    public async Task Drops_a_comment_that_matches_no_finding()
    {
        // A comment on line 99, which Roslyn never reported: invented by the model.
        _replies.Enqueue(() => Reply(ValidReply.Replace("\"line\": 12", "\"line\": 99")));

        var review = (await _reviewer.ReviewAsync("the diff", [Rethrow])).Result;

        Assert.Empty(review.Comments);
    }

    [Fact]
    public async Task Drops_a_fix_for_a_rule_that_has_no_one_line_fix()
    {
        _replies.Enqueue(() => Reply(ValidReply.Replace("CA2200", "CA2100")));

        var review = (await _reviewer.ReviewAsync("the diff", [Rethrow with { RuleId = "CA2100" }])).Result;

        Assert.Null(Assert.Single(review.Comments).Suggestion); // the explanation stays
    }

    [Fact]
    public async Task Drops_a_fix_that_contains_a_hidden_secret()
    {
        _replies.Enqueue(() => Reply(ValidReply.Replace("\"throw;\"", "\"Connect(\\\"***\\\"); throw;\"")));

        var review = (await _reviewer.ReviewAsync("the diff", [Rethrow])).Result;

        Assert.Null(Assert.Single(review.Comments).Suggestion);
    }

    [Theory]
    [InlineData("Sure! Here is my review: looks good.")] // not JSON
    [InlineData("""{ "comments": [] }""")]                // no summary
    public async Task Throws_when_the_reply_is_not_a_valid_review(string reply)
    {
        _replies.Enqueue(() => Reply(reply));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _reviewer.ReviewAsync("the diff", [Rethrow]));
    }

    [Fact]
    public async Task Retries_when_Gemini_is_busy()
    {
        _replies.Enqueue(() => throw new GeminiError(429));
        _replies.Enqueue(() => Reply(ValidReply));

        await _reviewer.ReviewAsync("the diff", [Rethrow]);

        Assert.Equal(2, _calls.Count);
    }

    [Fact]
    public async Task Retries_once_after_a_timeout()
    {
        _replies.Enqueue(() => throw new TaskCanceledException());
        _replies.Enqueue(() => Reply(ValidReply));

        await _reviewer.ReviewAsync("the diff", [Rethrow]);

        Assert.Equal(2, _calls.Count);
    }

    [Fact]
    public async Task Gives_up_after_a_second_timeout()
    {
        _replies.Enqueue(() => throw new TaskCanceledException());
        _replies.Enqueue(() => throw new GeminiError(503));
        _replies.Enqueue(() => throw new TaskCanceledException());

        await Assert.ThrowsAsync<TaskCanceledException>(() => _reviewer.ReviewAsync("the diff", [Rethrow]));
        Assert.Equal(3, _calls.Count);
    }

    [Fact]
    public async Task Does_not_retry_a_bad_request()
    {
        _replies.Enqueue(() => throw new GeminiError(400));

        await Assert.ThrowsAsync<GeminiError>(() => _reviewer.ReviewAsync("the diff", [Rethrow]));
        Assert.Single(_calls);
    }

    [Fact]
    public async Task Review_text_cannot_notify_GitHub_users_but_code_is_untouched()
    {
        _replies.Enqueue(() => Reply(ValidReply
            .Replace("Adds order saving.", "Thanks @octocat.")
            .Replace("\"throw;\"", "\"var path = @\\\"C:\\\\temp\\\";\"")));

        var review = (await _reviewer.ReviewAsync("the diff", [Rethrow])).Result;

        // Ordinal: the default comparison ignores the invisible character.
        Assert.DoesNotContain("@octocat", review.Summary, StringComparison.Ordinal);
        Assert.Equal("var path = @\"C:\\temp\";", review.Comments[0].Suggestion);
    }

    [Fact]
    public async Task Reports_the_model_tokens_and_time_used()
    {
        _replies.Enqueue(() => new ChatResponse(new ChatMessage(ChatRole.Assistant, ValidReply))
        {
            ModelId = "gemini-test",
            Usage = new UsageDetails { InputTokenCount = 700, OutputTokenCount = 150 },
        });

        var run = await _reviewer.ReviewAsync("the diff", [Rethrow]);

        Assert.Equal(("gemini-test", 700L, 150L), (run.Model, run.InputTokens, run.OutputTokens));
        Assert.True(run.Duration >= TimeSpan.Zero);
    }

    private static ChatResponse Reply(string text) => new(new ChatMessage(ChatRole.Assistant, text));

    private sealed class GeminiError : ClientResultException
    {
        public GeminiError(int status) : base("Fake Gemini error") => Status = status;
    }
}
