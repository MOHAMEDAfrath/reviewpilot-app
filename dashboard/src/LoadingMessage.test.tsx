import { act, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { LoadingMessage } from './LoadingMessage'

const waking = 'The server is waking up. This can take a minute.'

// A fake clock, so the test doesn't really wait 5 seconds.
beforeEach(() => { vi.useFakeTimers() })
afterEach(() => { vi.useRealTimers() })

test('explains the wait only after 5 seconds', () => {
  render(<LoadingMessage />)

  expect(screen.getByText('Loading reviews…')).toBeInTheDocument()
  act(() => { vi.advanceTimersByTime(4999) })
  expect(screen.queryByText(waking)).not.toBeInTheDocument()

  act(() => { vi.advanceTimersByTime(1) })
  expect(screen.getByText(waking)).toBeInTheDocument()
  expect(screen.getByText('Loading reviews…')).toBeInTheDocument()
})

test('stops its timer when it disappears', () => {
  const { unmount } = render(<LoadingMessage />)

  unmount()

  expect(vi.getTimerCount()).toBe(0)
})
