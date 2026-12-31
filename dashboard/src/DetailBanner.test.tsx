import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import type { ReviewDetail } from './api/types'
import { DetailBanner } from './DetailBanner'

const review: ReviewDetail = {
  id: 7, owner: 'test-owner', repo: 'test-repo', pullRequestNumber: 42,
  pullRequestUrl: 'https://github.com/test-owner/test-repo/pull/42',
  headSha: 'a1b2c3d4e5f6', model: 'test-model', promptVersion: 'v1',
  createdAt: new Date(2026, 11, 26, 14, 5).toISOString(), summary: 'Adds a test class.',
  inputTokens: 1840, outputTokens: 2412, durationMs: 4100,
  findings: [
    { path: 'a.cs', line: 1, ruleId: 'CA2200', severity: 'Medium', message: 'm' },
    { path: 'a.cs', line: 2, ruleId: 'CA2200', severity: 'Medium', message: 'm' },
  ],
  comments: [{ path: 'a.cs', line: 1, ruleId: 'CA2200', severity: 'Medium', body: 'b', suggestion: null }],
}

test('shows the pull request, the summary and the links', () => {
  render(<MemoryRouter><DetailBanner review={review} /></MemoryRouter>)

  expect(screen.getByRole('heading', { name: 'test-owner/test-repo #42' })).toBeInTheDocument()
  expect(screen.getByText(/^Reviewed Saturday 26 December at /)).toBeInTheDocument()
  expect(screen.getByText('Adds a test class.')).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'All reviews' })).toHaveAttribute('href', '/reviews')
  expect(screen.getByRole('link', { name: 'Open on GitHub' })).toHaveAttribute('href', review.pullRequestUrl)
})

test('shows each fact with its label', () => {
  render(<MemoryRouter><DetailBanner review={review} /></MemoryRouter>)

  const labels = screen.getAllByRole('term').map(x => x.textContent)
  const values = screen.getAllByRole('definition').map(x => x.textContent)
  expect(labels.map((label, i) => [label, values[i]])).toEqual([
    ['Findings', '2'],
    ['Comments', '1'],
    ['Commit', 'a1b2c3d'],
    ['Model', 'test-model'],
    ['Prompt version', 'v1'],
    // Built the same way as the page, so the test passes in any language setting.
    ['Tokens in / out', `${(1840).toLocaleString()} / ${(2412).toLocaleString()}`],
    ['Duration', '4.1 s'],
  ])
})
