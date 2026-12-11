const BASE = import.meta.env.VITE_API_URL || 'http://localhost:8080'

export class ApiError extends Error {
  constructor(status, message) {
    super(message)
    this.status = status
  }
}

// Every failure becomes an ApiError with a message that is fine to show to the user.
export async function api(path, { method = 'GET', body } = {}) {
  let res
  try {
    res = await fetch(BASE + path, {
      method,
      headers: body ? { 'Content-Type': 'application/json' } : undefined,
      body: body ? JSON.stringify(body) : undefined,
    })
  } catch {
    throw new ApiError(0, 'Cannot reach the server. Check that the backend is running, then try again.')
  }

  let data = null
  const text = await res.text()
  if (text) {
    try { data = JSON.parse(text) } catch { /* not JSON */ }
  }
  if (!res.ok) {
    const fallback = res.status >= 500 ? 'Something went wrong on the server.' : 'The request was not accepted.'
    throw new ApiError(res.status, data?.error || fallback)
  }
  return data
}