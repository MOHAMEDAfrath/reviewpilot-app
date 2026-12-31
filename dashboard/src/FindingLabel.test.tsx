import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { FindingLabel } from './FindingLabel'

test.each([
  [0, 'Clean'],
  [1, '1 finding'],
  [6, '6 findings'],
])('for %i findings it says "%s"', (count, text) => {
  render(<FindingLabel count={count} />)

  expect(screen.getByText(text)).toBeInTheDocument()
})
