import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api.js'
import { dhakaIso, formatDateTime, newKey, taka } from '../format.js'
import { ErrorBox, Notice, useBusy } from '../ui.jsx'

function TakePayment({ studentId, branch, due, onDone }) {
  const [amount, setAmount] = useState('')
  const [receivedAt, setReceivedAt] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [busy, run] = useBusy()
  // One key per attempt. If the same request is sent twice, the server returns the first receipt.
  // The key changes whenever the user edits the form, so a different payment never reuses it.
  const key = useRef(newKey())
  const edit = (set) => (e) => { set(e.target.value); key.current = newKey() }

  const submit = (e) => {
    e.preventDefault()
    run(async () => {
      setError(''); setNotice('')
      if (!branch) { setError('Choose your branch at the top of the page first.'); return }
      if (!/^\d+$/.test(amount) || Number(amount) < 1) {
        setError('Amount must be a whole number of taka, more than 0.'); return
      }
      try {
        const r = await api(`/students/${studentId}/payments`, {
          method: 'POST',
          body: { branchId: branch.id, amount: Number(amount), receivedAt: dhakaIso(receivedAt), idempotencyKey: key.current },
        })
        setNotice(`Receipt ${r.receiptNo}: ${taka(r.amount)} received. Due now ${taka(r.due)}.`)
        setAmount(''); setReceivedAt(''); key.current = newKey()
        onDone()
      } catch (err) { setError(err.message) }
    })
  }

  return (
    <section>
      <h2>Take payment</h2>
      {due === 0 ? <p className="hint">Nothing is due. This student has paid in full.</p> : (
        <form onSubmit={submit} className="row">
          <label>Amount (taka)
            <input value={amount} onChange={edit(setAmount)} inputMode="numeric" required />
          </label>
          <label>Time received (Bangladesh time)
            <input type="datetime-local" value={receivedAt} onChange={edit(setReceivedAt)} />
          </label>
          <button disabled={busy}>{busy ? 'Saving...' : 'Take payment'}</button>
        </form>
      )}
      <p className="hint">
        Received at: <b>{branch ? branch.name : 'no branch chosen'}</b>. Leave the time empty to use the current time.
      </p>
      <ErrorBox message={error} />
      <Notice message={notice} />
    </section>
  )
}

function PaymentRow({ p, onChanged }) {
  const [open, setOpen] = useState(false)
  const [reason, setReason] = useState('')
  const [error, setError] = useState('')
  const [busy, run] = useBusy()
  const reversed = Boolean(p.reversedAt)

  const reverse = () =>
    run(async () => {
      setError('')
      if (!reason.trim()) { setError('Write the reason for the reversal.'); return }
      try {
        await api(`/payments/${p.id}/reversal`, { method: 'POST', body: { reason: reason.trim() } })
        setOpen(false); setReason('')
        onChanged()
      } catch (err) {
        setError(err.message)
        if (err.status === 409) onChanged() // already reversed: show the current state
      }
    })

  return (
    <>
      <tr className={reversed ? 'reversed' : ''}>
        <td>{p.receiptNo}</td>
        <td className="num">{taka(p.amount)}</td>
        <td>{p.branchName}</td>
        <td>{formatDateTime(p.receivedAt)}</td>
        <td>
          {reversed
            ? <span className="bad">Reversed {formatDateTime(p.reversedAt)}: {p.reversalReason}</span>
            : <button className="secondary" onClick={() => setOpen((v) => !v)}>Reverse</button>}
        </td>
      </tr>
      {open && !reversed && (
        <tr>
          <td colSpan="5">
            <div className="row">
              <label>Reason for reversing {p.receiptNo}
                <input value={reason} onChange={(e) => setReason(e.target.value)} placeholder="For example: wrong student" />
              </label>
              <button onClick={reverse} disabled={busy}>{busy ? 'Reversing...' : 'Confirm reversal'}</button>
              <button className="secondary" onClick={() => setOpen(false)} disabled={busy}>Cancel</button>
            </div>
            <ErrorBox message={error} />
          </td>
        </tr>
      )}
    </>
  )
}

export default function StudentDetails({ id, branch }) {
  const [data, setData] = useState(null)
  const [error, setError] = useState('')

  const load = useCallback(async () => {
    try { setData(await api(`/students/${id}`)); setError('') } catch (e) { setError(e.message) }
  }, [id])
  useEffect(() => { load() }, [load])

  if (!data) return <><ErrorBox message={error} onRetry={load} />{!error && <p className="hint">Loading...</p>}</>
  const { student: s, courses, payments } = data

  return (
    <>
      <p><a href="#/students">&larr; All students</a></p>
      <h2 className="page">{s.name} <span className="hint">{s.mobile}</span></h2>
      <p className="hint">Program: {s.programName} &middot; Admitted at: {s.branchName}</p>
      <ErrorBox message={error} onRetry={load} />

      <section>
        <h2>Fees</h2>
        <table>
          <thead><tr><th>Course</th><th className="num">Fee</th></tr></thead>
          <tbody>{courses.map((c) => <tr key={c.courseId}><td>{c.courseName}</td><td className="num">{taka(c.fee)}</td></tr>)}</tbody>
          <tfoot>
            <tr><td>Total fee</td><td className="num">{taka(s.totalFee)}</td></tr>
            <tr><td>Discount ({s.discountPercent}%)</td><td className="num">- {taka(s.discountAmount)}</td></tr>
            <tr><td>Payable</td><td className="num">{taka(s.payable)}</td></tr>
            <tr><td>Total paid</td><td className="num">{taka(s.paid)}</td></tr>
            <tr><td><b>Due</b></td><td className="num"><b>{taka(s.due)}</b></td></tr>
          </tfoot>
        </table>
      </section>

      <TakePayment studentId={s.id} branch={branch} due={s.due} onDone={load} />

      <section>
        <h2>Payments and reversals</h2>
        <table>
          <thead><tr><th>Receipt</th><th className="num">Amount</th><th>Branch</th><th>Received (Bangladesh time)</th><th>Status</th></tr></thead>
          <tbody>
            {payments.map((p) => <PaymentRow key={p.id} p={p} onChanged={load} />)}
            {payments.length === 0 && <tr><td colSpan="5" className="hint">No payments yet.</td></tr>}
          </tbody>
        </table>
      </section>
    </>
  )
}