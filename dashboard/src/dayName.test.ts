import { expect, test } from 'vitest'
import { dayName, shortDateTime } from './dayName'

// Local time (month 11 is December), so the tests pass in any time zone.
const afternoon = new Date(2026, 11, 26, 14, 5).toISOString()

test('names the day', () => {
  expect(dayName(afternoon)).toBe('Saturday 26 December')
})

test('writes a short date and time', () => {
  expect(shortDateTime(afternoon)).toMatch(/^26 Dec, \d\d:05/)
})
