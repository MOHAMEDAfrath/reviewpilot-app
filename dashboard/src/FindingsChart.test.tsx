import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { ReviewSummary } from './api/types'
import { FindingsChart } from './FindingsChart'

function review(pullRequestNumber: number, findingCount: number): ReviewSummary {
  return {
    id: pullRequestNumber, owner: 'test-owner', repo: 'test-repo', pullRequestNumber,
    headSha: 'a1b2c3d', model: 'test-model', createdAt: '2026-12-26T14:05:00Z',
    findingCount, commentCount: 0, inputTokens: 100, outputTokens: 50, durationMs: 1000,
  }
}

function bars() {
  return screen.getAllByRole('listitem').map(li => ({
    count: li.querySelector('strong')?.textContent,
    height: li.querySelector<HTMLElement>('.bar')?.style.height,
    highest: li.querySelector('.highest') !== null,
  }))
}

test('draws one bar per review, with the biggest highlighted', () => {
  const newestFirst = [review(3, 2), review(2, 4), review(1, 0)]

  render(<FindingsChart reviews={newestFirst} />)

  expect(bars()).toEqual([
    { count: '2', height: '42.5%', highest: false },
    { count: '4', height: '85%', highest: true },
    { count: '0', height: '0%', highest: false },
  ])
})

test('works when every review is clean', () => {
  render(<FindingsChart reviews={[review(1, 0)]} />)

  expect(bars()).toEqual([{ count: '0', height: '0%', highest: false }])
})
