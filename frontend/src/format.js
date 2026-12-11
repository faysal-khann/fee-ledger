// Everything the user sees is in Bangladesh time, whatever timezone the computer uses.
const TZ = 'Asia/Dhaka'

export const taka = (n) => '৳' + Number(n ?? 0).toLocaleString('en-US')

const dateTime = new Intl.DateTimeFormat('en-GB', {
  timeZone: TZ, day: '2-digit', month: 'short', year: 'numeric',
  hour: '2-digit', minute: '2-digit', hour12: true,
})

// The server sends UTC. If a value has no zone marker, treat it as UTC.
const asUtc = (iso) => (/[zZ]$|[+-]\d\d:\d\d$/.test(iso) ? iso : iso + 'Z')

export const formatDateTime = (iso) => (iso ? dateTime.format(new Date(asUtc(iso))) : '')

export function todayInDhaka() {
  return new Intl.DateTimeFormat('en-CA', { timeZone: TZ }).format(new Date()) // YYYY-MM-DD
}

// <input type="datetime-local"> gives "2026-12-10T10:30" with no zone. It means Bangladesh time.
export function dhakaIso(value) {
  if (!value) return null
  return (value.length === 16 ? value + ':00' : value) + '+06:00'
}

export function newKey() {
  if (globalThis.crypto?.randomUUID) return crypto.randomUUID()
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0
    return (c === 'x' ? r : (r & 3) | 8).toString(16)
  })
}