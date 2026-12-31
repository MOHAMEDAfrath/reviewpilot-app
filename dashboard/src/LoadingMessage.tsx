import { useEffect, useState } from 'react'

export function LoadingMessage() {
  const [slow, setSlow] = useState(false)

  useEffect(() => {
    const timer = setTimeout(() => setSlow(true), 5000)
    return () => clearTimeout(timer)
  }, [])

  return (
    <>
      <p>Loading reviews…</p>
      {slow && <p>The server is waking up. This can take a minute.</p>}
    </>
  )
}