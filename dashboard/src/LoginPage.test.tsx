import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import { LoginPage } from './LoginPage'

test('says what ReviewPilot does', () => {
  render(<MemoryRouter><LoginPage /></MemoryRouter>)

  expect(screen.getByRole('heading', { name: 'Code reviews for C# pull requests' })).toBeInTheDocument()
})

test('links to sign-in and to the demo', () => {
  render(<MemoryRouter><LoginPage /></MemoryRouter>)

  expect(screen.getByRole('link', { name: 'Sign in with GitHub' })).toHaveAttribute('href', '/api/auth/login')
  expect(screen.getByRole('link', { name: 'See the demo' })).toHaveAttribute('href', '/reviews')
})
