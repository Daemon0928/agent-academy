import { Route, Routes, Link } from 'react-router'
import Dashboard from './pages/Dashboard'
import LessonPage from './pages/LessonPage'
import QuizPage from './pages/QuizPage'
import About from './pages/About'
import SessionMenu from './components/SessionMenu'

function App() {
  return (
    <div className="app">
      <header className="topbar">
        <Link to="/" className="brand">
          <span className="brand-mark">▲</span> AgentAcademy
        </Link>
        <span className="tagline">Learn agentic AI development in .NET</span>
        <nav className="topnav">
          <Link to="/about">About</Link>
          <SessionMenu />
        </nav>
      </header>
      <main className="content">
        <Routes>
          <Route path="/" element={<Dashboard />} />
          <Route path="/lessons/:slug" element={<LessonPage />} />
          <Route path="/quiz/:moduleSlug" element={<QuizPage />} />
          <Route path="/about" element={<About />} />
        </Routes>
      </main>
    </div>
  )
}

export default App
