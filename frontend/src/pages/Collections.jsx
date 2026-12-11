import { useCallback, useEffect, useState } from 'react'
import { api } from '../api.js'
import { formatDateTime, taka, todayInDhaka } from '../format.js'
import { ErrorBox } from '../ui.jsx'

export default function Collections({ branch }) {
  const [date, setDate] = useState(todayInDhaka)
  const [report, setReport] = useState(null)
  const [error, setError] = useState('')
  const [attempt, setAttempt] = useState(0)

  const load = useCallback(() => setAttempt((n) => n + 1), [])

  useEffect(() => {
    if (!branch || !date) { setReport(null); return }
    let current = true
    api(`/branches/${branch.id}/collections?date=${date}`)
      .then((r) => { if (current) { setReport(r); setError('') } })
      .catch((e) => { if (current) { setReport(null); setError(e.message) } })
    return () => { current = false }
  }, [branch, date, attempt])

  return (
    <>
      <h2 className="page">Daily collection</h2>
      <div className="row">
        <label>Date (Bangladesh time)
          <input type="date" value={date} onChange={(e) => setDate(e.target.value)} />
        </label>
        <button className="secondary" onClick={load}>Refresh</button>
      </div>
      <p className="hint">Branch: <b>{branch ? branch.name : 'no branch chosen'}</b>. Change it at the top of the page.</p>
      <ErrorBox message={error} onRetry={load} />

      {report && (
        <>
          <div className="cards">
            <div><span>Payments received</span><b>{taka(report.paymentsTotal)}</b><small>{report.paymentsCount} payments</small></div>
            <div><span>Reversed today</span><b>- {taka(report.reversalsTotal)}</b><small>{report.reversalsCount} reversals</small></div>
            <div className="net"><span>Cash to count</span><b>{taka(report.netCollection)}</b></div>
          </div>

          <section>
            <h2>Payments received</h2>
            <table>
              <thead><tr><th>Receipt</th><th>Student</th><th className="num">Amount</th><th>Time</th></tr></thead>
              <tbody>
                {report.payments.map((p) => (
                  <tr key={p.receiptNo}>
                    <td>{p.receiptNo}</td>
                    <td><a href={`#/students/${p.studentId}`}>{p.studentName}</a></td>
                    <td className="num">{taka(p.amount)}</td>
                    <td>{formatDateTime(p.receivedAt)}</td>
                  </tr>
                ))}
                {report.payments.length === 0 && <tr><td colSpan="4" className="hint">No payments on this day.</td></tr>}
              </tbody>
            </table>
          </section>

          <section>
            <h2>Reversals made</h2>
            <table>
              <thead><tr><th>Receipt</th><th>Student</th><th className="num">Amount</th><th>Reversed at</th><th>Reason</th></tr></thead>
              <tbody>
                {report.reversals.map((r) => (
                  <tr key={r.receiptNo}>
                    <td>{r.receiptNo}</td>
                    <td><a href={`#/students/${r.studentId}`}>{r.studentName}</a></td>
                    <td className="num">{taka(r.amount)}</td>
                    <td>{formatDateTime(r.reversedAt)}</td>
                    <td>{r.reason}</td>
                  </tr>
                ))}
                {report.reversals.length === 0 && <tr><td colSpan="5" className="hint">No reversals on this day.</td></tr>}
              </tbody>
            </table>
          </section>
        </>
      )}
    </>
  )
}