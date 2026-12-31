import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { FixLabel } from './FixLabel'

test.each([undefined, null, { fixed: 0, reported: 3 }])('shows nothing for %j', fixes => {
  const { container } = render(<FixLabel fixes={fixes} />)

  expect(container).toBeEmptyDOMElement()
})

test('shows that everything is fixed, in green', () => {
  render(<FixLabel fixes={{ fixed: 3, reported: 3 }} />)

  expect(screen.getByText('All fixed')).toHaveClass('label', 'clean')
})

test('shows how many are fixed, not in green', () => {
  render(<FixLabel fixes={{ fixed: 2, reported: 3 }} />)

  expect(screen.getByText('2 of 3 fixed')).toHaveClass('label')
  expect(screen.getByText('2 of 3 fixed')).not.toHaveClass('clean')
})
