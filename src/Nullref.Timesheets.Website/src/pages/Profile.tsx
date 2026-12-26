import { useState } from 'react'
import type { FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { useAuth } from '../auth/auth'
import { ApiError } from '../lib/api'
import { useChangePassword, useUpdateProfile } from '../lib/queries'
import { OutOfOffice } from '../components/OutOfOffice'
import { PasswordForm } from '../components/PasswordForm'
import { useToast } from '../components/toastContext'
import { Button, Card, Field, FormDialog, PageHeader } from '../components/ui'

/** The signed-in person's own details: their name and their password. */
export default function Profile() {
  const { user, adoptToken } = useAuth()
  const toast = useToast()
  const updateProfile = useUpdateProfile()
  const change = useChangePassword()
  const [name, setName] = useState(user?.displayName ?? '')
  const [current, setCurrent] = useState('')
  const [changing, setChanging] = useState(false)

  if (!user) return null

  const saveName = (e: FormEvent) => {
    e.preventDefault()
    updateProfile.mutate(name.trim(), { onSuccess: () => toast.show('Your name is saved.') })
  }

  return (
    <div className="stack">
      <PageHeader title="Your profile" subtitle={`${user.email} · ${user.role}`} />
      <Card title="Name">
        <form className="stack" onSubmit={saveName} aria-label="Your name">
          <Field label="Display name">
            {(id) => (
              <input id={id} required value={name} onChange={(e) => setName(e.target.value)} />
            )}
          </Field>
          {updateProfile.isError && (
            <p role="alert" className="state state-error">
              {updateProfile.error instanceof ApiError
                ? updateProfile.error.message
                : 'Could not save.'}
            </p>
          )}
          <div className="row row-end">
            <Button type="submit" variant="primary" busy={updateProfile.isPending}>
              Save name
            </Button>
          </div>
        </form>
      </Card>
      {user.role === 'Approver' && <OutOfOffice />}
      <Card
        title="Password"
        actions={
          <Button
            onClick={() => {
              change.reset()
              setChanging(true)
            }}
          >
            Change password
          </Button>
        }
      >
        <p className="muted">Changing it signs you out of every other device.</p>
      </Card>
      {changing && (
        <FormDialog
          title="Change password"
          onClose={() => {
            setCurrent('')
            setChanging(false)
          }}
        >
          <div className="stack">
            <Field label="Current password">
              {(id) => (
                <input
                  id={id}
                  type="password"
                  autoComplete="current-password"
                  value={current}
                  onChange={(e) => setCurrent(e.target.value)}
                />
              )}
            </Field>
            <PasswordForm
              submitLabel="Save new password"
              onCancel={() => {
                setCurrent('')
                setChanging(false)
              }}
              busy={change.isPending}
              error={change.error instanceof ApiError ? change.error.message : null}
              onSubmit={(next) =>
                change.mutate(
                  { current, next },
                  {
                    onSuccess: async (result) => {
                      // Every other session is signed out; this one carries on with the new token.
                      await adoptToken(result.accessToken)
                      setCurrent('')
                      setChanging(false)
                      toast.show('Your password is changed. Other devices have been signed out.')
                    },
                  },
                )
              }
            />
          </div>
        </FormDialog>
      )}
      <p>
        <Link to="/settings/notifications">Choose which messages you get</Link>
      </p>
    </div>
  )
}
