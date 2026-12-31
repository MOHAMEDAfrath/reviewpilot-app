import type { ReviewSummary } from './api/types'
import { Link } from 'react-router'
import { FindingLabel } from './FindingLabel'
import { FixLabel } from './FixLabel'

export function ReviewRow({ review }: { review: ReviewSummary }) {
  return (
    <tr>
      <td>
        <Link to={`/reviews/${review.id}`}>
          {review.owner}/{review.repo} <span>#{review.pullRequestNumber}</span>
        </Link>
      </td>
      <td><FindingLabel count={review.findingCount} /><FixLabel fixes={review.fixes} /></td>
      <td>{review.commentCount}</td>
      <td>{new Date(review.createdAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}</td>
    </tr>
  )
}
