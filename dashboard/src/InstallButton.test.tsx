import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { InstallButton } from './InstallButton'

test('links to the install page of the GitHub App', () => {
  render(<InstallButton />)

  expect(screen.getByRole('link', { name: 'Install on GitHub' }))
    .toHaveAttribute('href', 'https://github.com/apps/reviewpilot-afrath/installations/new')
})
