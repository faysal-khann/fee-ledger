import { useCallback, useEffect, useState } from 'react'
import { api } from '../api.js'
import { taka } from '../format.js'
import { ErrorBox } from '../ui.jsx'

export default function DueReport({ branch }) {
  const [report, setReport] = useState(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)
  const reload = useCallback(() => setAttempt((n) => n + 1), [])

  useEffect(() => {
    if (!branch) { setReport(null); return }
    let current = true
    api(`/branches/${branch.id}/due-report`)
      .then((r) => { if (current) { setReport(r); setError('') } })
      .catch((e) => { if (current) { setReport(null); setError(e.message) } })
    return () => { current = false }
  }, [branch, attempt])

  return (
    <>
      <h2 className="page">Due report</h2>
      <p className="hint">
        Students admitted at <b>{branch ? branch.name : 'no branch chosen'}</b>, split by program. Change the branch at the top of the page.{' '}
        <button className="secondary" onClick={reload}>Refresh</button>
      </p>
      <ErrorBox message={error} onRetry={reload} />

      {report && (
        <>
          <div className="cards">
            <div><span>Total due</span><b>{taka(report.totalDue)}</b><small>{report.studentsWithDue} of {report.students} students owe money</small></div>
            <div><span>Total payable</span><b>{taka(report.totalPayable)}</b></div>
            <div><span>Total paid</span><b>{taka(report.totalPaid)}</b></div>
          </div>
          <section>
            <h2>Due by program</h2>
            <table>
              <thead>
                <tr><th>Program</th><th className="num">Students</th><th className="num">With due</th><th className="num">Payable</th><th className="num">Paid</th><th className="num">Due</th></tr>
              </thead>
              <tbody>
                {report.programs.map((p) => (
                  <tr key={p.programId}>
                    <td>{p.programName}</td>
                    <td className="num">{p.students}</td>
                    <td className="num">{p.studentsWithDue}</td>
                    <td className="num">{taka(p.payable)}</td>
                    <td className="num">{taka(p.paid)}</td>
                    <td className="num"><b>{taka(p.due)}</b></td>
                  </tr>
                ))}
                {report.programs.length === 0 && <tr><td colSpan="6" className="hint">No students admitted at this branch yet.</td></tr>}
              </tbody>
            </table>
          </section>
        </>
      )}
    </>
  )
}