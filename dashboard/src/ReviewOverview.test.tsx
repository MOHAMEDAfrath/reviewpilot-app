import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { ReviewOverview } from './ReviewOverview'

function review(id: number, findingCount: number): ReviewSummary {
  return {
    id, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: id,
    headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
    findingCount, commentCount: 0, inputTokens: 100, outputTokens: 50, durationMs: 1000,
  }
}

function facts() {
  const labels = screen.getAllByRole('term').map(x => x.textContent)
  const values = screen.getAllByRole('definition').map(x => x.textContent)
  return labels.map((label, i) => [label, values[i]])
}

test('shows the numbers for all reviews, not only the loaded ones', () => {
  const totals = { totalCount: 45, totalWithFindings: 30, totalFindings: 99 }

  render(<ReviewOverview reviews={[review(1, 3), review(2, 0)]} totals={totals} />)

  expect(facts()).toEqual([
    ['Reviews', '45'],
    ['With something to fix', '30'],
    ['Findings', '99'],
  ])
})

test('the chart stays at the newest 20 when more reviews are loaded', () => {
  const newestFirst = Array.from({ length: 25 }, (_, i) => review(25 - i, 1))
  const totals = { totalCount: 25, totalWithFindings: 25, totalFindings: 25 }

  render(<ReviewOverview reviews={newestFirst} totals={totals} />)

  const bars = screen.getAllByRole('listitem')
  expect(bars).toHaveLength(20)
  expect(bars[0]).toHaveTextContent('#25')
  expect(bars[19]).toHaveTextContent('#6') // the oldest of the newest 20
  expect(screen.getByRole('heading', { name: 'Findings per review, newest 20' })).toBeInTheDocument()
})

test('the chart title is short when every review fits', () => {
  const totals = { totalCount: 1, totalWithFindings: 1, totalFindings: 3 }

  render(<ReviewOverview reviews={[review(1, 3)]} totals={totals} />)

  expect(screen.getByRole('heading', { name: 'Findings per review' })).toBeInTheDocument()
})
