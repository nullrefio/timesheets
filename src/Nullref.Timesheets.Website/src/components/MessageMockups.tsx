import type { MessageSample } from '../lib/api'

/** An email as it lands in an inbox: the real subject, preview and words, rendered from the sample the API builds from the live templates. */
export function EmailMockup({ sample, from }: { sample: MessageSample; from: string }) {
  return (
    <figure className="msg-email" aria-label={`Email: ${sample.subject}`}>
      <div className="msg-chrome" aria-hidden="true">
        <span />
        <span />
        <span />
      </div>
      <div className="msg-head">
        <b>{sample.subject}</b>
        <span className="muted">From {from}</span>
      </div>
      <div className="msg-body">
        {sample.paragraphs.map((p: string) => (
          <p key={p}>{p}</p>
        ))}
        {sample.buttonLabel && <span className="msg-button">{sample.buttonLabel}</span>}
      </div>
    </figure>
  )
}

/** A text message bubble with the real text. */
export function TextBubble({ sample }: { sample: MessageSample }) {
  if (!sample.sms) return null
  return (
    <figure className="msg-sms" aria-label="Text message">
      <p>{sample.sms}</p>
    </figure>
  )
}
