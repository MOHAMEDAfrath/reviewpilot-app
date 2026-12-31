using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class FixNoticeTests
{
    private const string Bot = "reviewpilot[bot]";
    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);
    private static readonly FixProgress TwoOfFour = new(2, 4);

    private static PostedReview Said(FixProgress progress, int minute = 0, string author = Bot) =>
        new(author, "Some text.\n\n" + ReviewFormatter.FixedBody(progress), Noon.AddMinutes(minute));

    [Fact]
    public void The_same_numbers_are_not_repeated()
    {
        Assert.True(FixNotice.AlreadySaid([Said(TwoOfFour)], Bot, TwoOfFour));
    }

    [Theory]
    [InlineData(1, 4)]  // one more is fixed now
    [InlineData(2, 3)]  // one more was reported since
    [InlineData(2, 40)] // similar text, other numbers
    public void Other_numbers_are_news(int isFixed, int reported)
    {
        Assert.False(FixNotice.AlreadySaid([Said(new FixProgress(isFixed, reported))], Bot, TwoOfFour));
    }

    [Fact]
    public void Only_our_last_message_counts()
    {
        PostedReview[] reviews = [Said(new FixProgress(1, 4), minute: 5), Said(TwoOfFour), new(Bot, "A review.", Noon.AddHours(1))];

        Assert.False(FixNotice.AlreadySaid(reviews, Bot, TwoOfFour)); // it went down to 1 in between
        Assert.True(FixNotice.AlreadySaid([.. reviews, Said(TwoOfFour, minute: 9)], Bot, TwoOfFour));
    }

    [Fact]
    public void Nothing_was_said_yet()
    {
        Assert.False(FixNotice.AlreadySaid([], Bot, TwoOfFour));
        Assert.False(FixNotice.AlreadySaid([Said(TwoOfFour, author: "octocat")], Bot, TwoOfFour));
    }
}
