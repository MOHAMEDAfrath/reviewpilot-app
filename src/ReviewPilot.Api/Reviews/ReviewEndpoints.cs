using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ReviewPilot.Api.Data;
using ReviewPilot.Api.SignIn;

namespace ReviewPilot.Api.Reviews;

/// <summary>Read-only API for the dashboard.</summary>
public static class ReviewEndpoints
{
    public const int MaxPageSize = 100;

    public static void MapReviewApi(this IEndpointRouteBuilder app)
    {
        var reviews = app.MapGroup("/api/reviews");
        reviews.MapGet("/", ListReviewsAsync);
        reviews.MapGet("/{id:long}", GetReviewAsync);
    }

    /// <summary>Errors for the paging query, or null when it's fine.</summary>
    public static Dictionary<string, string[]>? PagingErrors(int page, int pageSize)
    {
        var errors = new Dictionary<string, string[]>();
        if (page < 1)
            errors["page"] = ["page must be 1 or more."];
        if (pageSize is < 1 or > MaxPageSize)
            errors["pageSize"] = [$"pageSize must be between 1 and {MaxPageSize}."];
        return errors.Count == 0 ? null : errors;
    }

    public static async Task<Results<Ok<ReviewPage>, ValidationProblem>> ListReviewsAsync(
        ClaimsPrincipal user, IOptions<DashboardOptions> dashboard,
        IDbContextFactory<ReviewPilotDb> dbFactory, CancellationToken cancellationToken,
        int page = 1, int pageSize = 20)
    {
        if (PagingErrors(page, pageSize) is { } errors)
            return TypedResults.ValidationProblem(errors);

        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<StoredReview>().AsNoTracking()
            .VisibleTo(user, dashboard.Value.DemoOwner);
        // Counted by PostgreSQL inside the jsonb column, so the findings themselves aren't loaded.
        var total = await query.CountAsync(cancellationToken);
        var withFindings = await query.CountAsync(r => r.Findings.Any(), cancellationToken);
        var findings = await query.SumAsync(r => r.Findings.Count, cancellationToken);
        var rows = await query
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Mapped in memory: at most 100 rows, so counting the jsonb lists needs no special SQL.
        return TypedResults.Ok(new ReviewPage(
            [.. rows.Select(ReviewSummary.From)], page, pageSize, total, withFindings, findings));
    }

    /// <summary>One review with its findings and comments, or 404.</summary>
    public static async Task<Results<Ok<ReviewDetail>, NotFound>> GetReviewAsync(
        long id, ClaimsPrincipal user, IOptions<DashboardOptions> dashboard,
        IDbContextFactory<ReviewPilotDb> dbFactory, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<StoredReview>().AsNoTracking()
            .VisibleTo(user, dashboard.Value.DemoOwner);
        var data = await query.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

        if (data == null) return TypedResults.NotFound();

        return TypedResults.Ok(ReviewDetail.From(data));


    }
}
