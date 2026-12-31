import { useEffect, useState } from 'react'
import { useParams } from 'react-router'
import type { ReviewDetail } from './api/types'
import { CommentCard } from './CommentCard'
import { DetailBanner } from './DetailBanner'
import { findingId } from './findingId'
import { FindingsList } from './FindingsList'

export function ReviewDetailPage() {
    const { id } = useParams()
    const [review, setReview] = useState<ReviewDetail | null>(null)
    const [failed, setFailed] = useState(false)

    useEffect(() => {
        fetch(`/api/reviews/${id}`)
            .then(response => {
                if (!response.ok) throw new Error(`API returned ${response.status}`)
                return response.json()
            })
            .then((data: ReviewDetail) => setReview(data))
            .catch(() => setFailed(true))
    }, [id])

    if (failed) return <p>Review could not be loaded</p>
    if (review === null) return <p>Loading review…</p>

    return (
        <>
            <DetailBanner review={review} />
            {review.findings.length === 0 && <p>No problems found</p>}
            {review.findings.length > 0 && (
                <div className="review-body">
                    <FindingsList findings={review.findings} comments={review.comments} />
                    <div>
                        {review.comments.length === 0 && <p>Problems were found, but no comments were written</p>}
                        {review.comments.map(c => <CommentCard key={findingId(c)} comment={c} />)}
                    </div>
                </div>
            )}
        </>
    )
}
