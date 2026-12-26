import { useState } from 'react'
import type { DigestLine, DigestMargin } from '../lib/api'
import { useDigest, useSendDigest } from '../lib/queries'
import { Button, Card, ErrorState, InfoDialog, Spinner } from './ui'
import { useToast } from './toastContext'

/** The Monday digest: what it says now for the signed-in person's role, and a way to get one by email right away. */
export function DigestCard({ email }: { email: string }) {
  const [showing, setShowing] = useState(false)
  const digest = useDigest(showing)
  const send = useSendDigest()
  const toast = useToast()

  return (
    <Card title="Weekly digest">
      <p className="muted">
        A one-page summary of last week goes out on Monday morning, with a PDF. Switch it on or off
        in the table below.
      </p>
      <div className="row">
        <Button type="button" onClick={() => setShowing(true)} aria-haspopup="dialog">
          Preview
        </Button>
        <Button
          type="button"
          variant="primary"
          busy={send.isPending}
          onClick={() =>
            send.mutate(undefined, {
              onSuccess: () => toast.show(`The digest is on its way to ${email}.`),
            })
          }
        >
          Send me one now
        </Button>
      </div>
      {send.isError && <ErrorState error={send.error} />}
      {showing && (
        <InfoDialog title="Weekly digest preview" onClose={() => setShowing(false)}>
          {digest.isPending && <Spinner label="Building the digest" />}
          {digest.isError && (
            <ErrorState error={digest.error} retry={() => void digest.refetch()} />
          )}
          {digest.data && (
            <div className="digest-preview" aria-label="Digest preview">
              <h3>Week of {digest.data.weekLabel}</h3>
              <DigestLines title="Key figures" lines={digest.data.kpis} />
              <DigestLines title="Revenue at risk" lines={digest.data.revenueAtRisk} />
              <DigestLines title="Cash forecast" lines={digest.data.cashForecast} />
              <DigestMargins
                title={`Best five facilities by margin (${digest.data.marginPeriodLabel})`}
                rows={digest.data.topMargin}
              />
              <DigestMargins
                title={`Weakest five facilities by margin (${digest.data.marginPeriodLabel})`}
                rows={digest.data.bottomMargin}
              />
              <DigestLines title="Credentials expiring" lines={digest.data.credentials} />
            </div>
          )}
        </InfoDialog>
      )}
    </Card>
  )
}

function DigestLines({ title, lines }: { title: string; lines: DigestLine[] }) {
  if (lines.length === 0) return null
  return (
    <section>
      <h4>{title}</h4>
      <dl className="digest-lines">
        {lines.map((line) => (
          <div key={line.label}>
            <dt>{line.label}</dt>
            <dd>{line.value}</dd>
          </div>
        ))}
      </dl>
    </section>
  )
}

function DigestMargins({ title, rows }: { title: string; rows: DigestMargin[] }) {
  if (rows.length === 0) return null
  return (
    <section>
      <h4>{title}</h4>
      <div className="table-wrap">
        <table>
          <thead>
            <tr>
              <th>Facility</th>
              <th className="num">Billed</th>
              <th className="num">Margin</th>
              <th className="num">Margin %</th>
            </tr>
          </thead>
          <tbody>
            {rows.map((row) => (
              <tr key={row.name}>
                <td>{row.name}</td>
                <td className="num">{row.billed}</td>
                <td className="num">{row.margin}</td>
                <td className="num">{row.marginPercent}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </section>
  )
}
