using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class LimitNoticeTests
{
    private const string Bot = "reviewpilot[bot]";
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nothing_was_posted_on_a_pull_request_without_reviews()
    {
        Assert.False(LimitNotice.PostedToday([], Bot, Now));
    }

    [Theory]
    [InlineData("2026-12-30T00:00:00Z", true)]       // today starts exactly at midnight
    [InlineData("2026-12-30T14:59:00Z", true)]
    [InlineData("2026-12-29T23:59:30Z", false)]      // yesterday, although less than 24 hours ago
    [InlineData("2026-12-30T01:30:00+02:00", false)] // the 30th there, but still the 29th in UTC
    [InlineData("2026-12-29T23:30:00-02:00", true)]  // the 29th there, but already the 30th in UTC
    public void Only_a_message_from_today_in_UTC_counts(string submittedAt, bool expected)
    {
        var message = Message() with { SubmittedAt = DateTimeOffset.Parse(submittedAt) };

        Assert.Equal(expected, LimitNotice.PostedToday([message], Bot, Now));
    }

    [Fact]
    public void Someone_elses_message_does_not_count()
    {
        // Anyone can quote or copy our text. That must not silence the bot.
        Assert.False(LimitNotice.PostedToday([Message() with { Author = "octocat" }], Bot, Now));
    }

    [Fact]
    public void A_normal_review_does_not_count()
    {
        Assert.False(LimitNotice.PostedToday([Message() with { Body = "ReviewPilot found 2 issues." }], Bot, Now));
    }

    [Fact]
    public void The_three_rules_must_be_true_for_the_same_review()
    {
        PostedReview[] reviews =
        [
            Message() with { SubmittedAt = Now.AddDays(-1) },      // the message, but yesterday
            Message() with { Body = "ReviewPilot found 2 issues." }, // our bot today, but a normal review
            Message() with { Author = "octocat" },                 // the text today, but someone else
        ];

        Assert.False(LimitNotice.PostedToday(reviews, Bot, Now));
        Assert.True(LimitNotice.PostedToday([.. reviews, Message()], Bot, Now));
    }

    private static PostedReview Message() => new(Bot, ReviewFormatter.LimitBody(), Now.AddHours(-1));
}
