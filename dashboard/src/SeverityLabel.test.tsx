import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import type { Severity } from './api/types'
import { SeverityLabel } from './SeverityLabel'

test.each<Severity>(['Low', 'Medium', 'High', 'Critical'])('shows %s as a word, with its own colour', severity => {
  render(<SeverityLabel severity={severity} />)

  expect(screen.getByText(severity)).toHaveClass('severity', severity)
})
