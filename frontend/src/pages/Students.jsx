import { useEffect, useRef, useState } from 'react'
import { api } from '../api.js'
import { taka } from '../format.js'
import { ErrorBox } from '../ui.jsx'

export default function Students() {
  const [search, setSearch] = useState('')
  const [students, setStudents] = useState(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const latest = useRef(0)

  useEffect(() => {
    const mine = ++latest.current
    const timer = setTimeout(async () => {
      try {
        const list = await api(`/students?search=${encodeURIComponent(search.trim())}`)
        if (mine === latest.current) { setStudents(list); setError('') } // ignore answers to old searches
      } catch (e) {
        if (mine === latest.current) setError(e.message)
      }
    }, 250)
    return () => clearTimeout(timer)
  }, [search, attempt])

  return (
    <>
      <h2 className="page">Students</h2>
      <label>Search by name or mobile
        <input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="Type a name or mobile number" />
      </label>
      <ErrorBox message={error} onRetry={() => setAttempt((n) => n + 1)} />
      {students && (
        <table>
          <thead>
            <tr><th>Name</th><th>Mobile</th><th>Program</th><th className="num">Payable</th><th className="num">Paid</th><th className="num">Due</th></tr>
          </thead>
          <tbody>
            {students.map((s) => (
              <tr key={s.id}>
                <td><a href={`#/students/${s.id}`}>{s.name}</a></td>
                <td>{s.mobile}</td>
                <td>{s.programName}</td>
                <td className="num">{taka(s.payable)}</td>
                <td className="num">{taka(s.paid)}</td>
                <td className="num"><b>{taka(s.due)}</b></td>
              </tr>
            ))}
            {students.length === 0 && <tr><td colSpan="6" className="hint">No students found.</td></tr>}
          </tbody>
        </table>
      )}
    </>
  )
}