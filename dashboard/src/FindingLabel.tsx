export function FindingLabel({ count }: { count: number }) {
  if (count === 0) return <span className="label clean">Clean</span>

  return <span className="label">{count} {count === 1 ? 'finding' : 'findings'}</span>
}
