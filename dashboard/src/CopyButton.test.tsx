import { act, fireEvent, render, screen } from '@testing-library/react'
import { afterEach, beforeEach, expect, test, vi } from 'vitest'
import { CopyButton } from './CopyButton'

// The test browser has no clipboard, so use a fake one that remembers what was copied.
const writeText = vi.fn<(text: string) => Promise<void>>()

beforeEach(() => {
  vi.useFakeTimers()
  writeText.mockReset().mockResolvedValue()
  Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
})
afterEach(() => { vi.useRealTimers() })

// act waits until React has finished the async click.
async function click() {
  await act(async () => { fireEvent.click(screen.getByRole('button')) })
}

test('copies the text exactly, spaces included', async () => {
  render(<CopyButton text="    throw;" />)

  await click()

  expect(writeText).toHaveBeenCalledExactlyOnceWith('    throw;')
})

test('says "Copied!" for 2 seconds, then "Copy" again', async () => {
  render(<CopyButton text="throw;" />)
  expect(screen.getByRole('button')).toHaveTextContent(/^Copy$/)

  await click()
  expect(screen.getByRole('button')).toHaveTextContent('Copied!')

  act(() => { vi.advanceTimersByTime(1999) })
  expect(screen.getByRole('button')).toHaveTextContent('Copied!')
  act(() => { vi.advanceTimersByTime(1) })
  expect(screen.getByRole('button')).toHaveTextContent(/^Copy$/)
})

test('stops its timer when it disappears', async () => {
  const { unmount } = render(<CopyButton text="throw;" />)
  await click()

  unmount()

  expect(vi.getTimerCount()).toBe(0)
})
