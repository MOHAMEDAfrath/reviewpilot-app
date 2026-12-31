// The JSON the API returns. Keep in step with
// src/ReviewPilot.Api/Reviews/ReviewDtos.cs.

/** Who is signed in: the answer from GET /api/me. */
export type Me = {
  login: string
}

/** How many of the issues reported on the whole pull request are fixed. */
export type FixProgress = {
  fixed: number
  reported: number
}

/** One row in the review list. */
export type ReviewSummary = {
  id: number
  owner: string
  repo: string
  pullRequestNumber: number
  headSha: string
  model: string
  /** ISO 8601 text: JSON has no date type. Use new Date(createdAt) to format it. */
  createdAt: string
  findingCount: number
  commentCount: number
  inputTokens: number
  outputTokens: number
  durationMs: number
  /** Missing or null: not known, for example because nothing was pushed after the review. */
  fixes?: FixProgress | null
}

/** A page of the review list, newest first. */
export type ReviewPage = {
  items: ReviewSummary[]
  page: number
  pageSize: number
  totalCount: number
  totalWithFindings: number
  totalFindings: number
}

/** The numbers about all reviews, not only the loaded ones. */
export type ReviewTotals = Pick<ReviewPage, 'totalCount' | 'totalWithFindings' | 'totalFindings'>

/** How serious a finding is. The API sends the C# enum's name as text. */
export type Severity = 'Low' | 'Medium' | 'High' | 'Critical'

export type FindingDto = {
  path: string
  line: number
  ruleId: string
  severity: Severity
  message: string
}

export type CommentDto = {
  path: string
  line: number
  ruleId: string
  severity: Severity
  body: string
  suggestion: string | null
  /** The official page about the rule. Missing or null if there is none. */
  docsUrl?: string | null
}

/** One review with everything in it. */
export type ReviewDetail = {
  id: number
  owner: string
  repo: string
  pullRequestNumber: number
  pullRequestUrl: string
  headSha: string
  model: string
  promptVersion: string
  createdAt: string
  summary: string
  inputTokens: number
  outputTokens: number
  durationMs: number
  /** Missing or null: not known, for example because nothing was pushed after the review. */
  fixes?: FixProgress | null
  findings: FindingDto[]
  comments: CommentDto[]
}
