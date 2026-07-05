import { Route, Routes, Link } from 'react-router'
import Dashboard from './pages/Dashboard'
import LessonPage from './pages/LessonPage'
import QuizPage from './pages/QuizPage'

function App() {
  return (
    <div className="app">
      <header className="topbar">
        <Link to="/" className="brand">
          <span className="brand-mark">▲</span> AgentAcademy
        </Link>
        <span className="tagline">Learn agentic AI development in .NET</span>
      </header>
      <main className="content">
        <Routes>
          <Route path="/" element={<Dashboard />} />
          <Route path="/lessons/:slug" element={<LessonPage />} />
          <Route path="/quiz/:moduleSlug" element={<QuizPage />} />
        </Routes>
      </main>
    </div>
  )
}

export default App
