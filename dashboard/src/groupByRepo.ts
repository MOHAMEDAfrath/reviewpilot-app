import type { ReviewSummary } from './api/types'

export type RepoGroup = { repo: string; reviews: ReviewSummary[] }

/** Puts reviews of the same repo together. The repo with the newest review comes first. */
export function groupByRepo(reviews: ReviewSummary[]): RepoGroup[] {
  const groups: RepoGroup[] = []
   for (const review of reviews) {
    const repo = `${review.owner}/${review.repo}`
    const group = groups.find(g => g.repo === repo)

    if (group) {
      group.reviews.push(review);                                
    } else {
      groups.push({ repo: repo, reviews: [review] })  // a new group with this review in it
    }
  }
  return groups;
}
