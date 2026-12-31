import { Link, Navigate, Route, Routes, useLocation, useSearchParams } from 'react-router'
import { InstallButton } from './InstallButton'
import { LoginPage } from './LoginPage'
import { Logo } from './Logo'
import { ReviewDetailPage } from './ReviewDetailPage'
import { ReviewListPage } from './ReviewListPage'
import { SignInButton } from './SignInButton'
import { useMe } from './useMe'
import { DemoNotice } from './DemoNotice'

function App() {
  const { login, loading } = useMe() 
  const { pathname } = useLocation()
  const onLoginPage = pathname === '/'
  const [params] = useSearchParams() 

  return (
    <>
      <header className="top-bar">
        <Link className="brand" to="/"><Logo />ReviewPilot</Link>
        <div className="top-bar-actions">
          {onLoginPage && <Link className="wide-only" to="/reviews">Demo</Link>}
          {onLoginPage && <a className="wide-only" href="#how">How it works</a>}
          {/* The login page has its own, bigger button. */}
          {!loading && !onLoginPage && <SignInButton login={login} />}
          <InstallButton />
        </div>
      </header>
      {params.get('signin') === 'failed' && <p className="notice" role="alert">Sign-in did not work. Please try again.</p>}
      {!loading && login === null && pathname === '/reviews' && <DemoNotice />}
      <main className={onLoginPage ? 'full' : undefined}>
        <Routes>
          {/* The login page doesn't wait for the API, which may be asleep. */}
          <Route path='/' element={login === null ? <LoginPage /> : <Navigate to="/reviews" replace />} />
          <Route path='reviews' element={<ReviewListPage />} />
          <Route path='reviews/:id' element={<ReviewDetailPage />} />
        </Routes>
      </main>
    </>
  )
}

export default App
