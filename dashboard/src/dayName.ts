/** For example "Saturday 26 December", in the visitor's own time zone. */
export function dayName(createdAt: string): string {
  return new Date(createdAt)
    .toLocaleDateString('en-IE', { weekday: 'long', day: 'numeric', month: 'long' })
    .replace(',', '') // some browsers write "Saturday, 26 December"
}

/** For example "26 Dec, 14:05", for the rows of the list. */
export function shortDateTime(createdAt: string): string {
  const date = new Date(createdAt)
  const day = date.toLocaleDateString('en-IE', { day: 'numeric', month: 'short' })
  const time = date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })
  return `${day}, ${time}`
}
