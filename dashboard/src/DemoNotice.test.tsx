import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { DemoNotice } from './DemoNotice'

test('says that this is a demo and links to sign-in', () => {
  render(<DemoNotice />)

  expect(screen.getByText(/This is a demo/)).toBeInTheDocument()
  expect(screen.getByRole('link', { name: 'Sign in' })).toHaveAttribute('href', '/api/auth/login')
})
