import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { ReviewList } from './ReviewList'

const review: ReviewSummary = {
  id: 7, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42,
  headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
  findingCount: 3, commentCount: 2, inputTokens: 100, outputTokens: 50, durationMs: 1000,
}

test('shows one heading per day', () => {
  // Local times (month 11 is December), so the test passes in any time zone.
  const at = (day: number, hour: number) => new Date(2026, 11, day, hour).toISOString()
  render(
    <MemoryRouter>
      <ReviewList reviews={[
        { ...review, id: 3, createdAt: at(26, 14) },
        { ...review, id: 2, createdAt: at(26, 9) },
        { ...review, id: 1, createdAt: at(25, 17) },
      ]} />
    </MemoryRouter>)

  expect(screen.getAllByText(/December/).map(h => h.textContent))
    .toEqual(['Saturday 26 December', 'Friday 25 December'])
  expect(screen.getAllByRole('link')).toHaveLength(3)
})

test('shows each value under its own heading', () => {
  render(<MemoryRouter><ReviewList reviews={[review]} /></MemoryRouter>)

  // The table matches headings to values by position, so check them as pairs.
  const headings = screen.getAllByRole('columnheader').map(h => h.textContent)
  const values = screen.getAllByRole('cell').map(c => c.textContent)
  expect(headings.map((heading, i) => [heading, values[i]])).toEqual([
    ['Pull request', 'test-owner/test-repo #42'],
    ['Findings', '3 findings'],
    ['Comments', '2'],
    ['Reviewed', new Date(review.createdAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })],
  ])
})
