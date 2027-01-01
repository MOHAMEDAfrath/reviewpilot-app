import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { shortDateTime } from './dayName'
import { ReviewList } from './ReviewList'

const review: ReviewSummary = {
  id: 7, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42,
  headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
  findingCount: 3, commentCount: 2, inputTokens: 100, outputTokens: 50, durationMs: 1000,
}

test('shows one heading per repo', () => {
  render(
    <MemoryRouter>
      <ReviewList reviews={[
        { ...review, id: 3, repo: 'shop' },
        { ...review, id: 2, repo: 'blog' },
        { ...review, id: 1, repo: 'shop' },
      ]} />
    </MemoryRouter>)

  expect(screen.getAllByRole('rowheader').map(h => h.textContent)).toEqual(['test-owner/shop', 'test-owner/blog'])
  expect(screen.getAllByRole('link')).toHaveLength(3)
})

test('shows each value under its own heading', () => {
  render(<MemoryRouter><ReviewList reviews={[review]} /></MemoryRouter>)

  // The table matches headings to values by position, so check them as pairs.
  const headings = screen.getAllByRole('columnheader').map(h => h.textContent)
  const values = screen.getAllByRole('cell').map(c => c.textContent)
  expect(headings.map((heading, i) => [heading, values[i]])).toEqual([
    ['Pull request', '#42'],
    ['Findings', '3 findings'],
    ['Comments', '2'],
    ['Reviewed', shortDateTime(review.createdAt)],
  ])
})
