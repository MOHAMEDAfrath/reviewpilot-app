import type { ReviewSummary } from './api/types'

/**
 * Adds the next page to the reviews on screen, without repeating any. When a new review arrives
 * while someone reads, all pages move down, so the next page can start with a review they have.
 */
export function addPage(shown: ReviewSummary[], next: ReviewSummary[]): ReviewSummary[] {
  const newones = next.filter(x=>!shown.some(y=>y.id === x.id))
  return [...shown, ...newones];

}
