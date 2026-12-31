import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { addPage } from './addPage'

function review(id: number): ReviewSummary {
  return {
    id, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42, // the same PR: only the id differs
    headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
    findingCount: 0, commentCount: 0, inputTokens: 100, outputTokens: 50, durationMs: 1000,
  }
}

const reviews = (...ids: number[]) => ids.map(review)
const ids = (list: ReviewSummary[]) => list.map(r => r.id)

test('puts the next page after the reviews on screen', () => {
  expect(ids(addPage(reviews(5, 4), reviews(3, 2)))).toEqual([5, 4, 3, 2])
})

test('leaves out reviews that are already on screen', () => {
  expect(ids(addPage(reviews(5, 4), reviews(4, 3)))).toEqual([5, 4, 3])
})

test('changes nothing when the next page has nothing new', () => {
  expect(ids(addPage(reviews(5, 4), reviews(5, 4)))).toEqual([5, 4])
  expect(ids(addPage(reviews(5, 4), []))).toEqual([5, 4])
})

test('returns a new list and leaves the old one alone', () => {
  const shown = reviews(5, 4)

  const result = addPage(shown, reviews(3))

  expect(result).not.toBe(shown)
  expect(ids(shown)).toEqual([5, 4])
})
