import { lazy, Suspense } from 'react'
import { Link, NavLink, Route, Routes } from 'react-router'
import Dashboard from './pages/Dashboard'
import SessionMenu from './components/SessionMenu'

const LessonPage = lazy(() => import('./pages/LessonPage'))
const QuizPage = lazy(() => import('./pages/QuizPage'))
const About = lazy(() => import('./pages/About'))

function BrandMark() {
  return (
    <svg viewBox="0 0 32 32" aria-hidden="true">
      <path d="M7 22.5 16 5l9 17.5" />
      <path d="M10.2 17h11.6" />
      <circle cx="16" cy="24.5" r="2.5" />
    </svg>
  )
}

function App() {
  return (
    <div className="app">
      <header className="topbar-shell">
        <div className="topbar">
          <Link to="/" className="brand" aria-label="AgentAcademy home">
            <span className="brand-mark"><BrandMark /></span>
            <span className="brand-name">Agent<span>Academy</span></span>
          </Link>
          <span className="tagline">A practical path to production-grade AI agents</span>
          <nav className="topnav" aria-label="Primary navigation">
            <NavLink to="/" end className={({ isActive }) => isActive ? 'nav-link active' : 'nav-link'}>
              Curriculum
            </NavLink>
            <NavLink to="/about" className={({ isActive }) => isActive ? 'nav-link active' : 'nav-link'}>
              About
            </NavLink>
            <SessionMenu />
          </nav>
        </div>
      </header>

      <main className="content">
        <Suspense fallback={<div className="loading-state route-loading"><span className="loader" aria-hidden="true" /><div><strong>Opening page</strong><span>Just a moment…</span></div></div>}>
          <Routes>
            <Route path="/" element={<Dashboard />} />
            <Route path="/lessons/:slug" element={<LessonPage />} />
            <Route path="/quiz/:moduleSlug" element={<QuizPage />} />
            <Route path="/about" element={<About />} />
          </Routes>
        </Suspense>
      </main>

      <footer className="site-footer">
        <span>AgentAcademy</span>
        <span className="footer-dot" aria-hidden="true" />
        <span>Learn the system. Build the agent.</span>
      </footer>
    </div>
  )
}

export default App
