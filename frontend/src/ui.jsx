import { useRef, useState } from 'react'

export function ErrorBox({ message, onRetry }) {
  if (!message) return null
  return (
    <div className="error" role="alert">
      {message}
      {onRetry && <button className="link" onClick={onRetry}>Try again</button>}
    </div>
  )
}

export function Notice({ message }) {
  return message ? <div className="notice" role="status">{message}</div> : null
}

// Runs an action, but ignores further clicks until it finishes.
// The ref changes immediately, so even a very fast double click is caught.
export function useBusy() {
  const ref = useRef(false)
  const [busy, setBusy] = useState(false)
  const run = async (fn) => {
    if (ref.current) return undefined
    ref.current = true
    setBusy(true)
    try { return await fn() } finally { ref.current = false; setBusy(false) }
  }
  return [busy, run]
}