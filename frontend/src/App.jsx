import React, { useCallback, useEffect, useState } from 'react'
import { api } from './api.js'
import { ErrorBox } from './ui.jsx'
import Setup from './pages/Setup.jsx'
import Admission from './pages/Admission.jsx'
import Students from './pages/Students.jsx'
import StudentDetails from './pages/StudentDetails.jsx'
import Collections from './pages/Collections.jsx'
import DueReport from './pages/DueReport.jsx'

class Boundary extends React.Component {
  state = { failed: false }
  static getDerivedStateFromError() { return { failed: true } }
  render() {
    if (this.state.failed)
      return (
        <div className="error" role="alert">
          Something went wrong on this page. <button className="link" onClick={() => location.reload()}>Reload</button>
        </div>
      )
    return this.props.children
  }
}

function useHash() {
  const [hash, setHash] = useState(window.location.hash || '#/students')
  useEffect(() => {
    const onChange = () => setHash(window.location.hash || '#/students')
    window.addEventListener('hashchange', onChange)
    return () => window.removeEventListener('hashchange', onChange)
  }, [])
  return hash
}

const readStored = () => {
  try { return Number(localStorage.getItem('branchId')) || null } catch { return null }
}

export default function App() {
  const hash = useHash()
  const [branches, setBranches] = useState([])
  const [branchId, setBranchId] = useState(readStored)
  const [error, setError] = useState('')

  const loadBranches = useCallback(async () => {
    try {
      const list = await api('/branches')
      setBranches(list)
      setError('')
      setBranchId((current) => (list.some((b) => b.id === current) ? current : list[0]?.id ?? null))
    } catch (e) {
      setError(e.message)
    }
  }, [])
  useEffect(() => { loadBranches() }, [loadBranches])

  const chooseBranch = (value) => {
    const id = Number(value)
    setBranchId(id)
    try { localStorage.setItem('branchId', String(id)) } catch { /* storage not available */ }
  }

  const branch = branches.find((b) => b.id === branchId) || null
  const path = hash.replace(/^#/, '')
  const details = path.match(/^\/students\/(\d+)$/)

  let page
  if (details) page = <StudentDetails key={details[1]} id={details[1]} branch={branch} />
  else if (path === '/setup') page = <Setup onBranchesChanged={loadBranches} />
  else if (path === '/admission') page = <Admission branch={branch} />
  else if (path === '/collections') page = <Collections branch={branch} />
  else if (path === '/due') page = <DueReport branch={branch} />
  else page = <Students />

  const nav = [
    ['/students', 'Students'],
    ['/admission', 'Admission'],
    ['/collections', 'Daily collection'],
    ['/due', 'Due report'],
    ['/setup', 'Setup'],
  ]

  return (
    <>
      <header>
        <h1>Student Fee Ledger</h1>
        <label className="branch">
          Branch
          <select value={branchId ?? ''} onChange={(e) => chooseBranch(e.target.value)} disabled={branches.length === 0}>
            {branches.length === 0 && <option value="">No branch yet</option>}
            {branches.map((b) => (
              <option key={b.id} value={b.id}>{b.name} ({String(b.code).padStart(3, '0')})</option>
            ))}
          </select>
        </label>
        <nav>
          {nav.map(([to, label]) => (
            <a key={to} href={'#' + to} className={path === to || (to === '/students' && details) ? 'active' : ''}>{label}</a>
          ))}
        </nav>
      </header>
      <main>
        <ErrorBox message={error} onRetry={loadBranches} />
        {!error && branches.length === 0 && (
          <div className="notice">No branch yet. Create one in <a href="#/setup">Setup</a> first.</div>
        )}
        <Boundary key={hash}>{page}</Boundary>
      </main>
    </>
  )
}