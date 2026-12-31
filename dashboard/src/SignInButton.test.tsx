import { fireEvent, render, screen } from '@testing-library/react'
import { expect, test, vi } from 'vitest'
import { SignInButton } from './SignInButton'
import { signOut } from './signOut'

vi.mock('./signOut', () => ({ signOut: vi.fn() })) // the real one leaves the page

test('offers to sign in when nobody is signed in', () => {
  render(<SignInButton login={null} />)

  expect(screen.getByRole('link', { name: 'Sign in with GitHub' })).toHaveAttribute('href', '/api/auth/login')
  expect(screen.queryByRole('button', { name: 'Sign out' })).not.toBeInTheDocument()
})

test('shows who is signed in, and signs out when the button is clicked', () => {
  render(<SignInButton login="octocat" />)
  expect(screen.getByText('octocat')).toBeInTheDocument()
  expect(screen.queryByText('Sign in with GitHub')).not.toBeInTheDocument()

  fireEvent.click(screen.getByRole('button', { name: 'Sign out' }))

  expect(signOut).toHaveBeenCalledTimes(1)
})
