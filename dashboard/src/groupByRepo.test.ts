import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { groupByRepo } from './groupByRepo'

function review(id: number, repo: string, owner = 'octocat'): ReviewSummary {
  return {
    id, owner, repo, pullRequestNumber: id, headSha: 'a1b2c3d', model: 'm',
    createdAt: '2027-01-01T12:00:00Z',
    findingCount: 0, commentCount: 0, inputTokens: 1, outputTokens: 1, durationMs: 1,
  }
}

/** Only the names and ids, so a failing test is easy to read. */
const summary = (reviews: ReviewSummary[]) =>
  groupByRepo(reviews).map(g => [g.repo, g.reviews.map(r => r.id)])

test('puts reviews of the same repo together, also when others are in between', () => {
  expect(summary([review(4, 'shop'), review(3, 'blog'), review(2, 'shop'), review(1, 'blog')])).toEqual([
    ['octocat/shop', [4, 2]],
    ['octocat/blog', [3, 1]],
  ])
})

test('keeps repos with the same name but another owner apart', () => {
  expect(summary([review(2, 'shop'), review(1, 'shop', 'hubot')])).toEqual([
    ['octocat/shop', [2]],
    ['hubot/shop', [1]],
  ])
})

test('gives no groups when there are no reviews', () => {
  expect(groupByRepo([])).toEqual([])
})
