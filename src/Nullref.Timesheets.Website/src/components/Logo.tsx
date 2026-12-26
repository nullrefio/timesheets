/** The Timesheets mark: a clock face reading ten past ten. Decorative; the brand text beside it is the name. */
export function Logo({ size = 28, className }: { size?: number; className?: string }) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 64 64"
      aria-hidden="true"
      focusable="false"
      className={className ? `logo ${className}` : 'logo'}
    >
      <circle cx="32" cy="32" r="30" fill="var(--color-primary)" />
      <circle
        cx="32"
        cy="32"
        r="24.5"
        fill="none"
        stroke="var(--color-primary-text)"
        strokeOpacity="0.55"
        strokeWidth="1.5"
      />
      <path
        d="M32 11v4M53 32h-4M32 53v-4M11 32h4"
        stroke="var(--color-primary-text)"
        strokeWidth="3"
        strokeLinecap="round"
      />
      <path
        d="M32 32L22.5 22.5"
        stroke="var(--color-primary-text)"
        strokeWidth="4.5"
        strokeLinecap="round"
      />
      <path
        d="M32 32V17.5"
        stroke="var(--color-primary-text)"
        strokeWidth="3.5"
        strokeLinecap="round"
        transform="rotate(60 32 32)"
      />
      <circle cx="32" cy="32" r="3" fill="var(--color-primary-text)" />
    </svg>
  )
}
