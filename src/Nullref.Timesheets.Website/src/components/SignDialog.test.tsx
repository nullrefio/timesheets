import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../lib/api'
import { CLINICIAN_STATEMENT, SignDialog } from './SignDialog'

function mount(props: Partial<Parameters<typeof SignDialog>[0]> = {}) {
  const onConfirm = vi.fn()
  const view = render(
    <SignDialog
      open
      title="Submit this timesheet?"
      intro="The approver is asked to review it."
      statement={CLINICIAN_STATEMENT}
      nameRequired
      confirmLabel="Submit"
      onCancel={() => {}}
      onConfirm={onConfirm}
      {...props}
    />,
  )
  return { onConfirm, view }
}

describe('SignDialog', () => {
  it('cannot confirm until the box is ticked and a name is typed', async () => {
    const { onConfirm } = mount()
    const submit = screen.getByRole('button', { name: 'Submit' })
    expect(submit).toBeDisabled()

    await userEvent.click(screen.getByRole('switch', { name: CLINICIAN_STATEMENT }))
    expect(submit).toBeDisabled()

    await userEvent.type(screen.getByLabelText('Your full name'), '  Casey Nurse ')
    expect(submit).toBeEnabled()
    await userEvent.click(submit)
    expect(onConfirm).toHaveBeenCalledWith('Casey Nurse')
  })

  it('asks only for the name when there is no statement', async () => {
    const { onConfirm } = mount({ statement: undefined, confirmLabel: 'Approve' })
    expect(screen.queryByRole('switch')).not.toBeInTheDocument()
    await userEvent.type(screen.getByLabelText('Your full name'), 'Avery Approver')
    await userEvent.click(screen.getByRole('button', { name: 'Approve' }))
    expect(onConfirm).toHaveBeenCalledWith('Avery Approver')
  })

  it("shows the server's refusal of the name inside the dialog", () => {
    mount({
      error: new ApiError(422, 'Validation failed', {
        FullName: ['The name does not match the name on your profile.'],
      }),
    })
    expect(screen.getByRole('alert')).toHaveTextContent('does not match the name on your profile')
  })

  it('starts clean each time it opens', async () => {
    const { view } = mount()
    await userEvent.type(screen.getByLabelText('Your full name'), 'Casey')
    view.rerender(
      <SignDialog
        open={false}
        title="t"
        intro="i"
        statement={CLINICIAN_STATEMENT}
        nameRequired
        confirmLabel="Submit"
        onCancel={() => {}}
        onConfirm={() => {}}
      />,
    )
    view.rerender(
      <SignDialog
        open
        title="t"
        intro="i"
        statement={CLINICIAN_STATEMENT}
        nameRequired
        confirmLabel="Submit"
        onCancel={() => {}}
        onConfirm={() => {}}
      />,
    )
    expect(screen.getByLabelText('Your full name')).toHaveValue('')
  })
})
