import { useState } from 'react'
import type { FormEvent } from 'react'
import { useAuth } from '../auth/auth'
import type { FacilityBilling } from '../lib/api'
import { useFacilities, useFacilityBilling, useSaveFacilityBilling } from '../lib/queries'
import { SkeletonRows } from '../components/Skeletons'
import { useToast } from '../components/toastContext'
import { Button, Card, ErrorState, Field, PageHeader, Toggle } from '../components/ui'

const MAX_CONTACTS = 10

type Contact = { name: string; email: string; isCc: boolean }

/** Who each facility's invoices are emailed to, and whether unpaid ones are chased. */
export default function BillingSettings() {
  const { can } = useAuth()
  const facilities = useFacilities()
  const [facilityId, setFacilityId] = useState('')
  const billing = useFacilityBilling(facilityId)

  return (
    <div className="stack">
      <PageHeader
        title="Billing contacts"
        subtitle="Who gets a facility's invoices by email, and whether they are reminded about unpaid ones."
      />
      <Card>
        <Field label="Facility">
          {(id) => (
            <select id={id} value={facilityId} onChange={(e) => setFacilityId(e.target.value)}>
              <option value="">Choose...</option>
              {facilities.data?.map((f) => (
                <option key={f.facilityId} value={f.facilityId}>
                  {f.name}
                </option>
              ))}
            </select>
          )}
        </Field>
      </Card>
      {facilityId !== '' && billing.isPending && (
        <SkeletonRows label="Loading billing contacts..." />
      )}
      {billing.isError && <ErrorState error={billing.error} retry={() => void billing.refetch()} />}
      {facilityId !== '' && billing.data && (
        <BillingForm key={facilityId} billing={billing.data} manage={can('InvoiceManage')} />
      )}
    </div>
  )
}

function BillingForm({ billing, manage }: { billing: FacilityBilling; manage: boolean }) {
  const save = useSaveFacilityBilling()
  const toast = useToast()
  const [name, setName] = useState(billing.primaryName ?? '')
  const [email, setEmail] = useState(billing.primaryEmail ?? '')
  const [reminders, setReminders] = useState(billing.invoiceReminders)
  const [contacts, setContacts] = useState<Contact[]>(() => billing.contacts.map((c) => ({ ...c })))

  const change = (index: number, patch: Partial<Contact>) =>
    setContacts(contacts.map((c, i) => (i === index ? { ...c, ...patch } : c)))

  function submit(e: FormEvent) {
    e.preventDefault()
    save.mutate(
      {
        facilityId: billing.facilityId,
        body: {
          primaryName: name.trim() || null,
          primaryEmail: email.trim() || null,
          invoiceReminders: reminders,
          contacts: contacts.map((c) => ({ ...c, name: c.name.trim(), email: c.email.trim() })),
        },
      },
      { onSuccess: () => toast.show('Saved.') },
    )
  }

  return (
    <form className="stack" onSubmit={submit}>
      <Card title="Main contact">
        <p className="muted">The invoice email is written to this person.</p>
        <div className="form-grid">
          <Field label="Name">
            {(id) => (
              <input
                id={id}
                value={name}
                maxLength={200}
                disabled={!manage}
                onChange={(e) => setName(e.target.value)}
              />
            )}
          </Field>
          <Field label="Email">
            {(id) => (
              <input
                id={id}
                type="email"
                value={email}
                maxLength={254}
                disabled={!manage}
                onChange={(e) => setEmail(e.target.value)}
              />
            )}
          </Field>
        </div>
      </Card>
      <Card title="Other contacts">
        <p className="muted">
          A contact marked cc is copied on the main contact&apos;s email. Any other contact gets an
          email of their own.
        </p>
        {contacts.length > 0 && (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>Name</th>
                  <th>Email</th>
                  <th>Copied</th>
                  <th>
                    <span className="sr-only">Actions</span>
                  </th>
                </tr>
              </thead>
              <tbody>
                {contacts.map((c, i) => (
                  <tr key={i}>
                    <td>
                      <input
                        aria-label={`Name of contact ${i + 1}`}
                        value={c.name}
                        required
                        maxLength={200}
                        disabled={!manage}
                        onChange={(e) => change(i, { name: e.target.value })}
                      />
                    </td>
                    <td>
                      <input
                        aria-label={`Email of contact ${i + 1}`}
                        type="email"
                        value={c.email}
                        required
                        maxLength={254}
                        disabled={!manage}
                        onChange={(e) => change(i, { email: e.target.value })}
                      />
                    </td>
                    <td>
                      <Toggle
                        ariaLabel={`Copy contact ${i + 1} on the main email`}
                        checked={c.isCc}
                        disabled={!manage}
                        onChange={(on) => change(i, { isCc: on })}
                      />
                    </td>
                    <td>
                      {manage && (
                        <Button
                          size="sm"
                          variant="quiet"
                          aria-label={`Remove contact ${i + 1}`}
                          onClick={() => setContacts(contacts.filter((_, j) => j !== i))}
                        >
                          Remove
                        </Button>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {manage && (
          <div className="add-row">
            <Button
              disabled={contacts.length >= MAX_CONTACTS}
              onClick={() => setContacts([...contacts, { name: '', email: '', isCc: true }])}
            >
              Add contact
            </Button>
          </div>
        )}
      </Card>
      <Card title="Reminders">
        <Toggle
          checked={reminders}
          disabled={!manage}
          onChange={setReminders}
          label="Email reminders about unpaid invoices: three days before the due date, on it, and seven and fourteen days after"
        />
        {save.isError && <ErrorState error={save.error} />}
        {manage && (
          <div>
            <Button type="submit" variant="primary" busy={save.isPending}>
              Save billing contacts
            </Button>
          </div>
        )}
      </Card>
    </form>
  )
}
