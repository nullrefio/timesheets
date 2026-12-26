import { useState } from 'react'
import type { FormEvent } from 'react'
import type { NotificationSettings as Settings } from '../lib/api'
import { useAuth } from '../auth/auth'
import { DigestCard } from '../components/DigestCard'
import { useNotificationSettings, useSaveNotificationSettings } from '../lib/queries'
import { Button, Card, ErrorState, Field, PageHeader, Spinner, Toggle } from '../components/ui'
import { useToast } from '../components/toastContext'
import { formatUtcDate } from '../lib/format'

/** Where the person's texts go, their consent to them, and which messages they want by email and by text. */
export default function NotificationSettings() {
  const settings = useNotificationSettings()
  const { user, can } = useAuth()
  return (
    <div className="stack">
      <PageHeader
        title="Notifications"
        subtitle="Choose which messages reach you by email and by text."
      />
      {settings.isPending && <Spinner label="Loading your settings" />}
      {settings.isError && (
        <ErrorState error={settings.error} retry={() => void settings.refetch()} />
      )}
      {can('TimesheetView') && <DigestCard email={user?.email ?? 'you'} />}
      {/* Keyed on the saved copy so the form starts again from what the server holds after a save. */}
      {settings.data && (
        <SettingsForm key={JSON.stringify(settings.data)} settings={settings.data} />
      )}
    </div>
  )
}

function SettingsForm({ settings }: { settings: Settings }) {
  const save = useSaveNotificationSettings()
  const toast = useToast()
  const [phone, setPhone] = useState(settings.phoneNumber ?? '')
  const [consent, setConsent] = useState(settings.smsConsent)
  const [prefs, setPrefs] = useState(
    settings.preferences.map((p) => ({ kind: p.kind, emailOn: p.emailOn, smsOn: p.smsOn })),
  )

  const textsAvailable = consent && phone.trim() !== ''
  const choice = (kind: string) => prefs.find((p) => p.kind === kind)

  const change = (kind: string, patch: { emailOn?: boolean; smsOn?: boolean }) =>
    setPrefs((all) => all.map((p) => (p.kind === kind ? { ...p, ...patch } : p)))

  const submit = (e: FormEvent) => {
    e.preventDefault()
    save.mutate(
      {
        phoneNumber: phone.trim() || null,
        smsConsent: consent,
        // Turning consent off turns every text off with it, so the request is always one the API accepts.
        preferences: prefs.map((p) => ({ ...p, smsOn: consent && p.smsOn })),
      },
      {
        onSuccess: () => toast.show('Your notification settings are saved.'),
      },
    )
  }

  return (
    <form className="stack" onSubmit={submit} aria-label="Notification settings">
      <Card title="Text messages">
        <div className="form-grid">
          <Field label="Mobile number" hint="Any common way of writing it, with area code.">
            {(id) => (
              <input
                id={id}
                type="tel"
                autoComplete="tel"
                value={phone}
                maxLength={40}
                onChange={(e) => setPhone(e.target.value)}
              />
            )}
          </Field>
        </div>
        <Toggle
          className="consent"
          checked={consent}
          onChange={setConsent}
          label={settings.consentText}
        />
        {settings.smsConsentUtc && settings.smsConsent && (
          <p className="muted">Agreed {formatUtcDate(settings.smsConsentUtc)}.</p>
        )}
      </Card>

      <Card title="Which messages">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Message</th>
                <th>Email</th>
                <th>Text</th>
              </tr>
            </thead>
            <tbody>
              {settings.preferences.map((p) => (
                <tr key={p.kind}>
                  <td>
                    <b>{p.label}</b>
                    <div className="muted">{p.description}</div>
                  </td>
                  <td>
                    <Toggle
                      ariaLabel={`${p.label} by email`}
                      checked={p.emailLocked || (choice(p.kind)?.emailOn ?? false)}
                      disabled={p.emailLocked}
                      onChange={(on) => change(p.kind, { emailOn: on })}
                    />
                  </td>
                  <td>
                    <Toggle
                      ariaLabel={`${p.label} by text`}
                      checked={textsAvailable && (choice(p.kind)?.smsOn ?? false)}
                      disabled={!textsAvailable}
                      onChange={(on) => change(p.kind, { smsOn: on })}
                    />
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {!textsAvailable && (
          <p className="muted">Add a mobile number and agree above to turn texts on.</p>
        )}
      </Card>

      {save.isError && <ErrorState error={save.error} />}
      <div className="row row-end">
        <Button type="submit" variant="primary" busy={save.isPending}>
          Save settings
        </Button>
      </div>
    </form>
  )
}
