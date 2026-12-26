import { useEffect, useState } from 'react'
import { Field } from './ui'

/**
 * A search field that waits for a pause in typing before it changes the list, so every keystroke is not a request.
 * The value in the address bar is the truth; typing here only proposes the next one.
 */
export function SearchBox({
  value,
  onChange,
  label = 'Search',
  placeholder,
  delay = 300,
  inline,
}: {
  value: string
  onChange: (value: string) => void
  label?: string
  placeholder?: string
  delay?: number
  /** Puts the label beside the box instead of above it. */
  inline?: boolean
}) {
  const [text, setText] = useState(value)
  useEffect(() => setText(value), [value])
  useEffect(() => {
    if (text === value) return
    const timer = setTimeout(() => onChange(text), delay)
    return () => clearTimeout(timer)
  }, [text, value, delay, onChange])

  return (
    <Field label={label} inline={inline}>
      {(id) => (
        <input
          id={id}
          type="search"
          maxLength={100}
          value={text}
          placeholder={placeholder}
          onChange={(e) => setText(e.target.value)}
        />
      )}
    </Field>
  )
}
