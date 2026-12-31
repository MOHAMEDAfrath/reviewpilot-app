import type { ReviewSummary } from './api/types'

export type DayGroup = { day: string; reviews: ReviewSummary[] }

/** For example "Saturday 26 December", in the visitor's own time zone. */
export function dayName(createdAt: string): string {
  return new Date(createdAt)
    .toLocaleDateString('en-IE', { weekday: 'long', day: 'numeric', month: 'long' })
    .replace(',', '') // some browsers write "Saturday, 26 December"
}

/** Puts reviews from the same day together. They must already be in date order, as the API sends them. */
export function groupByDay(reviews: ReviewSummary[]): DayGroup[] {
  const groups: DayGroup[] = []
  for (const review of reviews) {
    const day = dayName(review.createdAt)
    const last = groups.at(-1)

    if (last?.day === day) {
      last.reviews.push(review)
    } else {
      groups.push({ day: day, reviews: [review] })
    }
  }

  return groups
}
