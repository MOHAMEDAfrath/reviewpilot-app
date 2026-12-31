import type { FixProgress } from './api/types'

/** How much of the pull request's reported issues is fixed: "All fixed" or "2 of 3 fixed". */
export function FixLabel({ fixes }: { fixes?: FixProgress | null }) {
  if (!fixes || fixes.fixed === 0) return null

  if (fixes.fixed === fixes.reported) return <span className="label clean">All fixed</span>

  return <span className="label">{fixes.fixed} of {fixes.reported} fixed</span>
}
