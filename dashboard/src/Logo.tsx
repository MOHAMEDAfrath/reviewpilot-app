/** Three bars, like the findings chart: the orange one is the problem to fix first. */
export function Logo() {
  return (
    // aria-hidden: the name is always written next to it, so screen readers can skip the picture.
    <svg className="logo" viewBox="0 0 21 20" aria-hidden="true">
      <rect x="0" y="0" width="5" height="20" fill="var(--accent)" />
      {/* currentColor = the text colour: white on the dark bar, dark on a white page. */}
      <rect x="8" y="6" width="5" height="14" fill="currentColor" />
      <rect x="16" y="12" width="5" height="8" fill="currentColor" />
    </svg>
  )
}
