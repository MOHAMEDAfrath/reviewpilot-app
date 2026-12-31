import { render, screen, within } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { CommentDto, FindingDto, Severity } from './api/types'
import { FindingsList } from './FindingsList'

const finding = (path: string, line: number, ruleId: string, severity: Severity): FindingDto =>
  ({ path, line, ruleId, severity, message: 'm' })
const commentOn = ({ path, line, ruleId, severity }: FindingDto): CommentDto =>
  ({ path, line, ruleId, severity, body: 'b', suggestion: null })

const a42 = finding('src/Orders/A.cs', 42, 'CA2016', 'Medium')
const b58 = finding('src/Orders/B.cs', 58, 'CA2200', 'Medium')
const b91 = finding('src/Orders/B.cs', 91, 'RP0001', 'High')

test('groups the findings by file', () => {
  render(<FindingsList findings={[a42, b58, b91]} comments={[a42, b58, b91].map(commentOn)} />)

  expect(screen.getByRole('heading', { name: '3 findings in 2 files' })).toBeInTheDocument()
  expect(screen.getAllByRole('heading', { level: 3 }).map(h => h.textContent)).toEqual(['A.cs', 'B.cs'])
  const lists = screen.getAllByRole('list')
    .map(list => within(list).getAllByRole('listitem').map(item => item.textContent))
  expect(lists).toEqual([['Line 42 CA2016 Medium'], ['Line 58 CA2200 Medium', 'Line 91 RP0001 High']])
})

test('links each finding to its comment', () => {
  render(<FindingsList findings={[b58]} comments={[commentOn(b58)]} />)

  expect(screen.getByRole('link', { name: 'Line 58 CA2200 Medium' }))
    .toHaveAttribute('href', `#${encodeURIComponent('src/Orders/B.cs:58:CA2200')}`)
})

test('shows a finding without a comment as plain text', () => {
  render(<FindingsList findings={[b58]} comments={[]} />)

  expect(screen.getByText('Line 58')).toBeInTheDocument()
  expect(screen.queryByRole('link')).not.toBeInTheDocument()
})

test('says "1 finding in 1 file"', () => {
  render(<FindingsList findings={[b58]} comments={[]} />)

  expect(screen.getByRole('heading', { name: '1 finding in 1 file' })).toBeInTheDocument()
})
