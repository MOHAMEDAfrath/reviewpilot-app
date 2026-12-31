import { useEffect, useState } from 'react'
import type { Me } from './api/types'

/** Asks the API who is signed in. login is null when nobody is, or while we don't know yet. */
export function useMe(): { login: string | null; loading: boolean } {
  const [login, setLogin] = useState<string | null>(null)
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    fetch('/api/me')
      .then(response => {
        if (!response.ok) throw new Error('Not signed in')
        return response.json()
      })
      .then((me: Me) => setLogin(me.login))
      .catch(() => setLogin(null))
      .finally(() => setLoading(false))
  }, [])

  return { login, loading }
}
