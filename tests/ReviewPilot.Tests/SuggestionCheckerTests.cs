using Microsoft.Extensions.Logging.Abstractions;
using ReviewPilot.Api.Analysis;
using ReviewPilot.Api.GitHub;
using ReviewPilot.Api.Reviews;

namespace ReviewPilot.Tests;

public class SuggestionCheckerTests
{
    private static readonly RoslynReviewer Roslyn = RoslynReviewer.CreateDefault(NullLogger<RoslynReviewer>.Instance);

    // Line 6 and line 11: throw ex; (CA2200)
    private static readonly SourceFile File = new("Demo.cs", """
        class Demo
        {
            void A()
            {
                try { A(); } catch (Exception ex) {
                    throw ex;
                }
            }
            void B()
            {
                try { B(); } catch (Exception ex) { throw ex; }
            }
        }
        """.ReplaceLineEndings("\n"), Enumerable.Range(1, 13).ToHashSet());

    private static ReviewComment Comment(int line, string? suggestion) =>
        new("Demo.cs", line, "CA2200", "Loses the stack trace.", suggestion);

    private static async Task<IEnumerable<string?>> SuggestionsAfterCheckAsync(params ReviewComment[] comments)
    {
        var review = await SuggestionChecker.RemoveBrokenAsync(new ReviewResult("Summary", comments), [File], Roslyn);

        Assert.Equal(comments.Select(c => c.Body), review.Comments.Select(c => c.Body)); // no comment is lost
        return review.Comments.Select(c => c.Suggestion);
    }

    [Fact]
    public async Task Keeps_a_fix_that_works()
    {
        Assert.Equal(["            throw;"], await SuggestionsAfterCheckAsync(Comment(6, "            throw;")));
    }

    [Theory]
    [InlineData("private readonly object _gate = new();")] // belongs in the class, not in a method
    [InlineData("throw ex")]
    [InlineData("throw ex; // fixed")]                      // the finding is still there
    public async Task Drops_a_fix_that_does_not_work(string suggestion)
    {
        Assert.Equal([null], await SuggestionsAfterCheckAsync(Comment(6, suggestion)));
    }

    [Theory]
    [InlineData("Prices[id] = price;", "ConcurrentDictionary[id] = price;", false)] // from a real answer of Gemini
    [InlineData("return Find(id).Total;", "return Find(id)?.Total;", false)]        // decimal? isn't decimal
    [InlineData("return orders.First().Total;", "return orders.Last().Total;", true)] // Order is in another file
    public async Task Drops_a_fix_that_adds_a_compiler_error(string line, string suggestion, bool kept)
    {
        var file = new SourceFile("Shop.cs", $$"""
            class Shop
            {
                static readonly Dictionary<int, decimal> Prices = new();
                record Item(decimal Total);
                Item Find(int id) => new(id);
                decimal M(int id, decimal price, List<Order> orders)
                {
                    {{line}}
                    return 0;
                }
            }
            """.ReplaceLineEndings("\n"), new HashSet<int> { 8 });
        var comment = new ReviewComment("Shop.cs", 8, "RP0006", "Explanation", suggestion);

        var problems = await SuggestionChecker.FindProblemsAsync([comment], [file], Roslyn);

        Assert.Equal(kept ? [] : ["doesn't compile"], problems.Values);
    }

    [Fact]
    public async Task Judges_each_fix_on_its_own()
    {
        // The first fix has two lines, so everything below it moves down one line.
        const string good = "            Console.WriteLine(ex);\n            throw;";
        const string bad = "        try { B(); } catch (Exception ex) { throw ex; } // still wrong";

        Assert.Equal([good, null], await SuggestionsAfterCheckAsync(Comment(6, good), Comment(11, bad)));
    }

    [Fact]
    public async Task Two_fixes_for_one_line_are_tried_separately()
    {
        const string bad = "            throw ex; ";

        Assert.Equal([null, "            throw;"],
            await SuggestionsAfterCheckAsync(Comment(6, bad), Comment(6, "            throw;")));
    }

    [Fact]
    public async Task A_comment_without_a_fix_stays_as_it_is()
    {
        Assert.Equal([null], await SuggestionsAfterCheckAsync(Comment(6, null)));
    }
}
