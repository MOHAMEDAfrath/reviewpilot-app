import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { dayName, groupByDay } from './groupByDay'

// Local times (month 11 is December), so the test passes in any time zone.
function review(id: number, day: number, hour: number): ReviewSummary {
  return {
    id, owner: 'o', repo: 'r', pullRequestNumber: id, headSha: 'a1b2c3d', model: 'm',
    createdAt: new Date(2026, 11, day, hour).toISOString(),
    findingCount: 0, commentCount: 0, inputTokens: 1, outputTokens: 1, durationMs: 1,
  }
}

test('names the day', () => {
  expect(dayName(new Date(2026, 11, 26, 14).toISOString())).toBe('Saturday 26 December')
})

test('puts reviews from the same day together, in the order given', () => {
  const groups = groupByDay([review(4, 26, 14), review(3, 26, 0), review(2, 25, 23), review(1, 23, 9)])

  expect(groups.map(g => [g.day, g.reviews.map(r => r.id)])).toEqual([
    ['Saturday 26 December', [4, 3]],
    ['Friday 25 December', [2]],
    ['Wednesday 23 December', [1]],
  ])
})

test('gives no groups when there are no reviews', () => {
  expect(groupByDay([])).toEqual([])
})
