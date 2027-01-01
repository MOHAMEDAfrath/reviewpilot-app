import type { ReviewSummary } from './api/types'
import { Link } from 'react-router'
import { FindingLabel } from './FindingLabel'
import { FixLabel } from './FixLabel'
import { shortDateTime } from './dayName'

export function ReviewRow({ review }: { review: ReviewSummary }) {
  return (
    <tr>
      <td>
        {/* The repo is in the heading above. Screen readers can list links alone, so they get the full name. */}
        <Link to={`/reviews/${review.id}`} aria-label={`${review.owner}/${review.repo} #${review.pullRequestNumber}`}>
          #{review.pullRequestNumber}
        </Link>
      </td>
      <td><FindingLabel count={review.findingCount} /><FixLabel fixes={review.fixes} /></td>
      <td>{review.commentCount}</td>
      <td>{shortDateTime(review.createdAt)}</td>
    </tr>
  )
}
