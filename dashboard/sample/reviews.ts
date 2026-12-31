// Made-up reviews for working on the design. Only the dev server uses this
// file (see sampleApi.ts); it is never part of the built app.
import type { CommentDto, ReviewDetail, Severity } from '../src/api/types.ts'

type Rule = { severity: Severity; message: string; body: string; suggestion: string | null }

const rules: Record<string, Rule> = {
  CA2200: {
    severity: 'Medium',
    message: 'Re-throwing caught exception changes stack information',
    body: '"throw ex;" makes the log point at this line instead of where the failure happened. A bare "throw;" keeps the original trace.',
    suggestion: 'throw;',
  },
  CA2016: {
    severity: 'Medium',
    message: "Forward the 'cancellationToken' parameter to the method",
    body: 'If the caller disconnects, this query keeps running for nobody. Pass the token on so the database can stop early.',
    suggestion: 'return await _db.Orders\n    .FirstOrDefaultAsync(o => o.Id == id, cancellationToken);',
  },
  CA1854: {
    severity: 'Low',
    message: "Prefer 'TryGetValue' over a 'ContainsKey' check",
    body: 'This looks the key up twice. TryGetValue does it once.',
    suggestion: 'if (_prices.TryGetValue(sku, out var price))',
  },
  RP0001: {
    severity: 'High',
    message: 'Empty catch block hides failures',
    body: 'A failed save looks like a success here, and nothing is logged. Decide whether the caller should know, then log the error or let it through.',
    suggestion: null,
  },
}

type Place = [ruleId: string, path: string, line: number]

let nextId = 1

function review(
  repo: string, pullRequestNumber: number, createdAt: string, durationMs: number,
  summary: string, places: Place[] = [], uncommented = 0,
): ReviewDetail {
  const id = nextId++
  const comments: CommentDto[] = places.map(([ruleId, path, line]) => (
    { path, line, ruleId, severity: rules[ruleId].severity, body: rules[ruleId].body, suggestion: rules[ruleId].suggestion,
      docsUrl: ruleId.startsWith('CA')
        ? `https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/${ruleId.toLowerCase()}`
        : 'https://learn.microsoft.com/dotnet/standard/exceptions/best-practices-for-exceptions' }))
  return {
    id, owner: 'octo', repo, pullRequestNumber,
    pullRequestUrl: `https://github.com/octo/${repo}/pull/${pullRequestNumber}`,
    headSha: (id * 0x1b2c3d4).toString(16).padStart(8, '0').repeat(5),
    model: 'gemini-3.5-flash-lite', promptVersion: '3c54ba4b', createdAt, summary,
    inputTokens: 1000 + places.length * 280, outputTokens: 40 + places.length * 124, durationMs,
    findings: places.map(([ruleId, path, line]) => (
      { path, line, ruleId, severity: rules[ruleId].severity, message: rules[ruleId].message })),
    // The last few findings can be left without a comment, as when Gemini misses one.
    comments: comments.slice(0, comments.length - uncommented),
  }
}

const newest: ReviewDetail[] = [
  review('billing-api', 308, '2026-12-23T10:12:00Z', 2600,
    'Adds an invoice export. One exception loses its stack trace.',
    [['CA2200', 'src/Export/InvoiceExporter.cs', 73]]),
  review('identity', 62, '2026-12-23T16:30:00Z', 1100, 'Renames the token settings. No problems found.'),
  review('shop', 124, '2026-12-24T09:05:00Z', 3300,
    'Adds discounts to the basket. Two small problems in the price lookup.',
    [['CA1854', 'src/Pricing/PriceList.cs', 31], ['CA2016', 'src/Pricing/DiscountStore.cs', 18]]),
  review('billing-api', 309, '2026-12-24T11:48:00Z', 1300, 'Updates the invoice text. No problems found.'),
  review('shop', 125, '2026-12-24T14:21:00Z', 5200,
    'Reworks stock updates. Failures can go unnoticed in two places.',
    [['RP0001', 'src/Stock/StockUpdater.cs', 44], ['RP0001', 'src/Stock/StockUpdater.cs', 80],
      ['CA2200', 'src/Stock/StockClient.cs', 27], ['CA2016', 'src/Stock/StockClient.cs', 52]]),
  review('identity', 63, '2026-12-25T08:40:00Z', 2400,
    'Adds a lockout after failed sign-ins. One query ignores cancellation.',
    [['CA2016', 'src/Users/UserStore.cs', 96]]),
  review('billing-api', 310, '2026-12-25T12:02:00Z', 3500,
    'Adds retries to the payment client. Two problems in its error handling.',
    [['CA2200', 'src/Payments/PaymentClient.cs', 61], ['RP0001', 'src/Payments/PaymentClient.cs', 88]]),
  review('shop', 126, '2026-12-25T15:10:00Z', 1100, 'Tidies up the product page model. No problems found.'),
  review('billing-api', 311, '2026-12-25T17:48:00Z', 6900,
    'Moves refunds to a background job. Several failures would be lost without a trace, so read the empty catch blocks first.',
    [['RP0001', 'src/Refunds/RefundJob.cs', 39], ['RP0001', 'src/Refunds/RefundJob.cs', 71],
      ['CA2200', 'src/Refunds/RefundService.cs', 22], ['CA2200', 'src/Refunds/RefundService.cs', 58],
      ['CA2016', 'src/Refunds/RefundStore.cs', 34], ['CA1854', 'src/Refunds/RefundRules.cs', 15]], 1),
  review('shop', 127, '2026-12-26T09:22:00Z', 2800,
    'Speeds up the stock lookup. One dictionary is read twice.',
    [['CA1854', 'src/Stock/StockCache.cs', 47]]),
  review('identity', 64, '2026-12-26T11:40:00Z', 1200, 'Updates the sign-in page text. No problems found.'),
  review('shop', 128, '2026-12-26T14:05:00Z', 4100,
    'Three problems in how orders handle failure and cancellation. The empty catch block matters most: it can lose an order without anyone noticing.',
    [['CA2016', 'src/Orders/OrderRepository.cs', 42], ['CA2200', 'src/Orders/OrderService.cs', 58],
      ['RP0001', 'src/Orders/OrderService.cs', 91]]),
].reverse()

// Pull requests that got a push after their review: partly fixed, fixed, and nothing fixed yet.
const fixedCounts: Record<number, number> = { 128: 2, 127: 1, 311: 0, 310: 2 }
for (const r of newest) {
  const fixed = fixedCounts[r.pullRequestNumber]
  if (fixed !== undefined) r.fixes = { fixed, reported: r.findings.length }
}

// Older, simpler ones, three a day, so that there is a second page to load.
const older = Array.from({ length: 18 }, (_, i) => {
  const day = 22 - Math.floor(i / 3)
  const hour = 16 - (i % 3) * 3
  return review(['shop', 'billing-api', 'identity'][i % 3], 60 + 18 - i, `2026-12-${day}T${hour}:15:00Z`, 1500,
    'An older review.', i % 4 === 0 ? [] : [['CA2016', 'src/Older/Store.cs', 20 + i]])
})

/** Newest first, like the real API. */
export const sampleReviews: ReviewDetail[] = [...newest, ...older]
