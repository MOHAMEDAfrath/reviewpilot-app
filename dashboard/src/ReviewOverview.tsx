import type { ReviewSummary, ReviewTotals } from './api/types'
import { FindingsChart } from './FindingsChart'
import { Fact } from './Fact'

// More bars than this are too thin to read.
const maxBars = 20

/** The numbers count all reviews. The chart shows the newest ones; `reviews` must be newest first. */
export function ReviewOverview({ reviews, totals }: { reviews: ReviewSummary[]; totals: ReviewTotals }) {

  return (
    <section className="overview card">
      <dl className="stats">
        <Fact label="Reviews" value={totals.totalCount} />
        <Fact label="With something to fix" value={totals.totalWithFindings} />
        <Fact label="Findings" value={totals.totalFindings} />
      </dl>
      <div>
        <h2>Findings per review{totals.totalCount > maxBars && `, newest ${maxBars}`}</h2>
        <FindingsChart reviews={reviews.slice(0, maxBars)} />
      </div>
    </section>
  )
}
