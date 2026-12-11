import { useCallback, useEffect, useState } from 'react'
import { api } from '../api.js'
import { taka } from '../format.js'
import { ErrorBox, useBusy } from '../ui.jsx'

export default function Admission({ branch }) {
  const [programs, setPrograms] = useState([])
  const [programId, setProgramId] = useState('')
  const [chosen, setChosen] = useState([])
  const [name, setName] = useState('')
  const [mobile, setMobile] = useState('')
  const [discount, setDiscount] = useState('0')
  const [error, setError] = useState('')
  const [loadError, setLoadError] = useState('')
  const [result, setResult] = useState(null)
  const [busy, run] = useBusy()

  const load = useCallback(async () => {
    try { setPrograms(await api('/programs')); setLoadError('') } catch (e) { setLoadError(e.message) }
  }, [])
  useEffect(() => { load() }, [load])

  const program = programs.find((p) => String(p.id) === programId)

  const toggle = (id) => setChosen((list) => (list.includes(id) ? list.filter((x) => x !== id) : [...list, id]))

  const submit = (e) => {
    e.preventDefault()
    run(async () => {
      setError(''); setResult(null)
      if (!branch) { setError('Create a branch in Setup and choose it at the top first.'); return }
      if (!program) { setError('Choose a program.'); return }
      if (chosen.length === 0) { setError('Choose at least one course.'); return }
      try {
        const saved = await api('/students', {
          method: 'POST',
          body: {
            branchId: branch.id, programId: program.id, name, mobile,
            courseIds: chosen, discountPercent: Number(discount || 0),
          },
        })
        setResult(saved)
        setName(''); setMobile(''); setDiscount('0'); setChosen([])
      } catch (err) { setError(err.message) }
    })
  }

  return (
    <>
      <h2 className="page">Admission</h2>
      <p className="hint">The student will be admitted at: <b>{branch ? branch.name : 'no branch chosen'}</b></p>
      <ErrorBox message={loadError} onRetry={load} />
      <form onSubmit={submit}>
        <div className="row">
          <label>Student name<input value={name} onChange={(e) => setName(e.target.value)} required /></label>
          <label>Mobile (01XXXXXXXXX)
            <input value={mobile} onChange={(e) => setMobile(e.target.value)} inputMode="numeric" maxLength={11} required />
          </label>
          <label>Discount %
            <input type="number" min="0" max="100" step="0.01" value={discount} onChange={(e) => setDiscount(e.target.value)} className="small" />
          </label>
        </div>
        <label>Program
          <select value={programId} onChange={(e) => { setProgramId(e.target.value); setChosen([]) }} required>
            <option value="">Choose a program</option>
            {programs.map((p) => <option key={p.id} value={p.id}>{p.name}</option>)}
          </select>
        </label>
        {program && (
          <fieldset>
            <legend>Courses</legend>
            {program.courses.map((c) => (
              <label key={c.id} className="check">
                <input type="checkbox" checked={chosen.includes(c.id)} onChange={() => toggle(c.id)} />
                {c.name} - {taka(c.fee)}
              </label>
            ))}
          </fieldset>
        )}
        <button disabled={busy}>{busy ? 'Saving...' : 'Admit student'}</button>
      </form>
      <ErrorBox message={error} />

      {result && (
        <section className="result">
          <h2>Admitted: {result.student.name}</h2>
          <table>
            <thead><tr><th>Course</th><th className="num">Fee</th></tr></thead>
            <tbody>{result.courses.map((c) => <tr key={c.courseId}><td>{c.courseName}</td><td className="num">{taka(c.fee)}</td></tr>)}</tbody>
            <tfoot>
              <tr><td>Total fee</td><td className="num">{taka(result.student.totalFee)}</td></tr>
              <tr><td>Discount ({result.student.discountPercent}%)</td><td className="num">- {taka(result.student.discountAmount)}</td></tr>
              <tr><td><b>Payable</b></td><td className="num"><b>{taka(result.student.payable)}</b></td></tr>
            </tfoot>
          </table>
          <p><a href={`#/students/${result.student.id}`}>Open student and take payment</a></p>
        </section>
      )}
    </>
  )
}