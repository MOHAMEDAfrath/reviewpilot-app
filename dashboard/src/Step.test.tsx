import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { Step } from './Step'

test('shows the title and the text in a list item', () => {
  render(<ol><Step title="You open a pull request">GitHub tells ReviewPilot.</Step></ol>)

  const item = screen.getByRole('listitem')
  expect(screen.getByRole('heading', { level: 3, name: 'You open a pull request' })).toBeInTheDocument()
  expect(item.querySelector('p')).toHaveTextContent('GitHub tells ReviewPilot.')
})
