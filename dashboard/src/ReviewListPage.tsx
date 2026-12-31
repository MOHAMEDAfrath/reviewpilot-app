import { useEffect, useState } from 'react'
import type { ReviewPage, ReviewSummary } from './api/types'
import { ReviewList } from './ReviewList'
import { ReviewOverview } from './ReviewOverview'
import { LoadingMessage } from './LoadingMessage'
import { addPage } from './addPage'

export function ReviewListPage() {
  const [reviews, setReviews] = useState<ReviewSummary[]>([])
  // The API's last answer: its totals count all reviews, not only the loaded ones.
  const [totals, setTotals] = useState<ReviewPage | null>(null)
  const [loading, setLoading] = useState(true)
  const [failed, setFailed] = useState(false)
  const [attempt, setAttempt] = useState(0)
  const [page, setPage] = useState(1)
  const [loadingMore, setLoadingMore] = useState(false)
  const [moreFailed, setMoreFailed] = useState(false)

  function tryAgain() {
    setFailed(false)
    setLoading(true)
    setAttempt(attempt + 1)
  }

  function showMore() {
    const next = page + 1
    setLoadingMore(true);
    setMoreFailed(false);
    fetch(`/api/reviews?page=${next}`)
      .then(response => {
        if (!response.ok) throw new Error(`API returned ${response.status}`)
        return response.json()
      })
      .then((data: ReviewPage) => {
        setReviews(addPage(reviews, data.items))
        setTotals(data)
        setPage(next)
      })
      .catch(() => setMoreFailed(true))
      .finally(() => setLoadingMore(false))
  }

  useEffect(() => {
    fetch('/api/reviews')
      .then(response => {
        if (!response.ok) throw new Error(`API returned ${response.status}`)
        return response.json()
      })
      .then((data: ReviewPage) => {
        setReviews(data.items)
        setTotals(data)
      })
      .catch(() => setFailed(true))
      .finally(() => setLoading(false))
  }, [attempt])
  return (
    <>
      <h1>Reviews</h1>
      {loading && <LoadingMessage />}
      {failed &&
        <>
          <p>Reviews could not be loaded</p>
          <button className="button" onClick={tryAgain}>Try again</button>
        </>
      }
      {!loading && !failed && reviews.length === 0 && <p>No reviews yet</p>}
      {reviews.length > 0 && totals && <ReviewOverview reviews={reviews} totals={totals} />}
      {reviews.length > 0 && <ReviewList reviews={reviews} />}
      {totals && page * totals.pageSize < totals.totalCount && <button className="button show-more" onClick={showMore} disabled={loadingMore}>{loadingMore ? 'Loading…' : 'Show more'}</button> }
      {moreFailed && <p className="show-more-error">More reviews could not be loaded</p>} 
    </>
  )
}
