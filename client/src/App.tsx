import { Route, Routes, Link } from 'react-router'
import Dashboard from './pages/Dashboard'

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
        </Routes>
      </main>
    </div>
  )
}

export default App
