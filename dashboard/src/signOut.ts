/** Removes the cookie, then loads the page again so it shows what visitors see. */
export async function signOut(): Promise<void> {
  await fetch('/api/auth/logout', { method: 'POST' })
  window.location.assign('/')
}
