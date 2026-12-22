import { act, render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Toaster, toastManager } from '../toast'

it('should show a toast raised from outside React, and update it by id', async () => {
  render(<Toaster />)

  act(() => {
    toastManager.add({ id: 'net', title: 'First title', description: 'Details', timeout: 0 })
  })
  expect(await screen.findByText('First title')).toBeTruthy()
  expect(screen.getByText('Details')).toBeTruthy()

  act(() => {
    toastManager.add({ id: 'net', title: 'Second title', timeout: 0 })
  })
  expect(await screen.findByText('Second title')).toBeTruthy()
  expect(screen.queryByText('First title')).toBeNull()
})
