import type { ReviewSummary } from './api/types'
import { ReviewRow } from './ReviewRow'
import { groupByRepo } from './groupByRepo'

export function ReviewList({ reviews }: { reviews: ReviewSummary[] }) {
    return (
        <table className="card">
            <thead>
                <tr>
                    <th>Pull request</th>
                    <th>Findings</th>
                    <th>Comments</th>
                    <th>Reviewed</th>
                </tr>
            </thead>
            {groupByRepo(reviews).map(group => (
                <tbody key={group.repo}>
                    <tr className="repo">
                        <th colSpan={4} scope="rowgroup">{group.repo}</th>
                    </tr>
                    {group.reviews.map(x => (
                        <ReviewRow key={x.id} review={x} />
                    ))}
                </tbody>
            ))}
        </table>
    )
}
