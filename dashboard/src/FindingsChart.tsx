import type { ReviewSummary } from './api/types'

/** `reviews` must be newest first. The style puts the newest on the right. */
export function FindingsChart({ reviews }: { reviews: ReviewSummary[] }) {
  const highest = Math.max(1, ...reviews.map(r => r.findingCount))

  return (
    <ul className="chart">
      {reviews.map(r => (
        <li key={r.id}>
          <div className="bar-area">
            <strong>{r.findingCount}</strong>
            <div
              className= {r.findingCount == highest ? "bar highest":"bar"}
              style={{ height: `${r.findingCount / highest * 85}%` }}
            />
          </div>
          {r.repo}<br />#{r.pullRequestNumber}
        </li>
      ))}
    </ul>
  )
}