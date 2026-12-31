import { signOut } from './signOut'

export function SignInButton({ login }: { login: string | null }) {
  if (login === null) return <a href="/api/auth/login">Sign in with GitHub</a>

  return (
    <div className="signed-in">
      <span>{login}</span>
      <button className="link-button" onClick={signOut}>Sign out</button>
    </div>
  )
}
