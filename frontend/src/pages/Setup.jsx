import { useCallback, useEffect, useState } from 'react'
import { api } from '../api.js'
import { taka } from '../format.js'
import { ErrorBox, Notice, useBusy } from '../ui.jsx'

const isWhole = (v) => /^\d+$/.test(String(v).trim())

function BranchForm({ onCreated }) {
  const [name, setName] = useState('')
  const [code, setCode] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, run] = useBusy()

  const submit = (e) => {
    e.preventDefault()
    run(async () => {
      setError(''); setNotice('')
      if (!isWhole(code) || Number(code) < 1 || Number(code) > 999) {
        setError('Branch code must be a number from 1 to 999.'); return
      }
      try {
        await api('/branches', { method: 'POST', body: { name, code: Number(code) } })
        setNotice(`Branch "${name}" created.`)
        setName(''); setCode('')
        onCreated()
      } catch (err) { setError(err.message) }
    })
  }

  return (
    <section>
      <h2>Create branch</h2>
      <form onSubmit={submit} className="row">
        <label>Name<input value={name} onChange={(e) => setName(e.target.value)} required /></label>
        <label>Code (1-999)
          <input value={code} onChange={(e) => setCode(e.target.value)} inputMode="numeric" required />
        </label>
        <button disabled={busy}>{busy ? 'Saving...' : 'Create branch'}</button>
      </form>
      <p className="hint">The code becomes the first 3 digits of this branch's receipt numbers.</p>
      <ErrorBox message={error} />
      <Notice message={notice} />
    </section>
  )
}

function ProgramForm({ onCreated }) {
  const [name, setName] = useState('')
  const [courses, setCourses] = useState([{ name: '', fee: '' }])
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, run] = useBusy()

  const change = (i, field, value) =>
    setCourses((list) => list.map((c, idx) => (idx === i ? { ...c, [field]: value } : c)))

  const submit = (e) => {
    e.preventDefault()
    run(async () => {
      setError(''); setNotice('')
      if (courses.some((c) => !isWhole(c.fee))) {
        setError('Every course fee must be a whole number of taka.'); return
      }
      try {
        await api('/programs', {
          method: 'POST',
          body: { name, courses: courses.map((c) => ({ name: c.name, fee: Number(c.fee) })) },
        })
        setNotice(`Program "${name}" created.`)
        setName(''); setCourses([{ name: '', fee: '' }])
        onCreated()
      } catch (err) { setError(err.message) }
    })
  }

  return (
    <section>
      <h2>Create program</h2>
      <form onSubmit={submit}>
        <label>Program name
          <input value={name} onChange={(e) => setName(e.target.value)} required />
        </label>
        <h3>Courses</h3>
        {courses.map((c, i) => (
          <div className="row" key={i}>
            <label>Course name
              <input value={c.name} onChange={(e) => change(i, 'name', e.target.value)} required />
            </label>
            <label>Fee (taka)
              <input value={c.fee} onChange={(e) => change(i, 'fee', e.target.value)} inputMode="numeric" required />
            </label>
            {courses.length > 1 && (
              <button type="button" className="secondary" onClick={() => setCourses((l) => l.filter((_, x) => x !== i))}>
                Remove
              </button>
            )}
          </div>
        ))}
        <div className="row">
          <button type="button" className="secondary" onClick={() => setCourses((l) => [...l, { name: '', fee: '' }])}>
            + Add course
          </button>
          <button disabled={busy}>{busy ? 'Saving...' : 'Create program'}</button>
        </div>
      </form>
      <ErrorBox message={error} />
      <Notice message={notice} />
    </section>
  )
}

function CourseFee({ course, onSaved }) {
  const [fee, setFee] = useState(String(course.fee))
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const [busy, run] = useBusy()

  const save = () =>
    run(async () => {
      setError(''); setMessage('')
      if (!isWhole(fee)) { setError('Fee must be a whole number of taka.'); return }
      try {
        await api(`/courses/${course.id}`, { method: 'PATCH', body: { fee: Number(fee) } })
        setMessage('Saved. Students already admitted keep their old fee.')
        onSaved()
      } catch (err) { setError(err.message) }
    })

  return (
    <tr>
      <td>{course.name}</td>
      <td>{taka(course.fee)}</td>
      <td>
        <input className="small" value={fee} onChange={(e) => { setFee(e.target.value); setMessage('') }} inputMode="numeric" />{' '}
        <button className="secondary" onClick={save} disabled={busy || fee === String(course.fee)}>
          {busy ? 'Saving...' : 'Change fee'}
        </button>
        {message && <span className="ok"> {message}</span>}
        {error && <span className="bad"> {error}</span>}
      </td>
    </tr>
  )
}

export default function Setup({ onBranchesChanged }) {
  const [programs, setPrograms] = useState([])
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try { setPrograms(await api('/programs')); setError('') } catch (e) { setError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])

  return (
    <>
      <h2 className="page">Setup (admin)</h2>
      <BranchForm onCreated={onBranchesChanged} />
      <ProgramForm onCreated={load} />
      <section>
        <h2>Programs and fees</h2>
        <ErrorBox message={error} onRetry={load} />
        {programs.length === 0 && !error && <p className="hint">No programs yet.</p>}
        {programs.map((p) => (
          <div key={p.id}>
            <h3>{p.name}</h3>
            <table>
              <thead><tr><th>Course</th><th>Current fee</th><th>Change fee</th></tr></thead>
              <tbody>
                {p.courses.map((c) => <CourseFee key={`${c.id}-${c.fee}`} course={c} onSaved={load} />)}
              </tbody>
            </table>
          </div>
        ))}
      </section>
    </>
  )
}