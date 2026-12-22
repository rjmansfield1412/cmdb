import { Field, Input } from '@fluentui/react-components'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { FormDialog } from './FormDialog'

it('focuses its first field, and stays visible to screen readers', async () => {
  render(
    <FormDialog open title="Edit zone" submitting={false} error={undefined} onSubmit={() => {}} onCancel={() => {}}>
      <Field label="Name">
        <Input />
      </Field>
    </FormDialog>,
  )
  expect(screen.getByLabelText('Name')).toHaveFocus()
  // Fluent decides what to hide a quarter of a second after a dialog opens.
  await new Promise((resolve) => setTimeout(resolve, 400))
  expect(screen.getByRole('dialog', { name: 'Edit zone' })).toBeInTheDocument()
})

it('sends a form once, however often Save is pressed', async () => {
  const onSubmit = vi.fn()
  const dialog = (submitting: boolean) => (
    <FormDialog open title="Edit zone" submitting={submitting} error={undefined} onSubmit={onSubmit} onCancel={() => {}}>
      <Field label="Name">
        <Input />
      </Field>
    </FormDialog>
  )
  const { rerender } = render(dialog(false))
  await userEvent.type(screen.getByLabelText('Name'), 'EU{Enter}')
  rerender(dialog(true))
  await userEvent.type(screen.getByLabelText('Name'), '{Enter}')
  await userEvent.click(screen.getByRole('button', { name: 'Saving…' }))
  expect(onSubmit).toHaveBeenCalledTimes(1)
})
