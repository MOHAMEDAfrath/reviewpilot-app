import type { Severity } from './api/types'

/** How serious a finding is, as a small coloured label. */
export function SeverityLabel({ severity }: { severity: Severity }) {
  return <span className={`severity ${severity}`}>{severity}</span>
}
