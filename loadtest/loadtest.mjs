// Load test for the Student Fee Ledger API. Needs Node 18 or newer. No packages to install.
//
//   node loadtest/loadtest.mjs
//
// Settings (environment variables, all optional):
//   API_URL=http://localhost:8080   STUDENTS=40   PAYMENTS_PER_STUDENT=15
//   CONCURRENCY=50                  HOT_REQUESTS=200
//
// It creates its own branch, programs and students, so it can run against a database that has data.
// Run the backend in Release mode for meaningful numbers:  dotnet run -c Release
import os from 'node:os'
import { randomUUID } from 'node:crypto'

const API = (process.env.API_URL || 'http://localhost:8080').replace(/\/$/, '')
const STUDENTS = Number(process.env.STUDENTS || 40)
const PER_STUDENT = Number(process.env.PAYMENTS_PER_STUDENT || 15)
const CONCURRENCY = Number(process.env.CONCURRENCY || 50)
const HOT_REQUESTS = Number(process.env.HOT_REQUESTS || 200)
const FEE = 1000 // each normal student owes 1000 and pays 100 at a time, so 10 payments fit
const HOT_FEE = 10000 // the "hot" student owes 10000, so 100 payments fit
const PAY = 100

const checks = []
const check = (name, ok, detail = '') => {
  checks.push({ name, ok, detail })
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${detail ? '  (' + detail + ')' : ''}`)
}

async function call(method, path, body) {
  const start = performance.now()
  let status = 0
  let data = null
  try {
    const res = await fetch(API + path, {
      method,
      headers: body ? { 'content-type': 'application/json' } : undefined,
      body: body ? JSON.stringify(body) : undefined,
    })
    status = res.status
    const text = await res.text()
    try { data = text ? JSON.parse(text) : null } catch { data = null }
  } catch (e) {
    data = { error: String(e.message || e) }
  }
  return { status, data, ms: performance.now() - start }
}

async function mustCall(method, path, body) {
  const r = await call(method, path, body)
  if (r.status < 200 || r.status >= 300) {
    console.error(`Setup failed: ${method} ${path} -> ${r.status} ${JSON.stringify(r.data)}`)
    console.error(`Is the backend running at ${API}?`)
    process.exit(2)
  }
  return r.data
}

async function runPool(tasks, concurrency) {
  const results = new Array(tasks.length)
  let next = 0
  const worker = async () => {
    for (;;) {
      const i = next++
      if (i >= tasks.length) return
      results[i] = await tasks[i]()
    }
  }
  await Promise.all(Array.from({ length: Math.min(concurrency, tasks.length) }, worker))
  return results
}

const percentile = (sorted, p) => (sorted.length ? sorted[Math.min(sorted.length - 1, Math.floor((p / 100) * sorted.length))] : 0)

function summarise(name, results, seconds) {
  const lat = results.map((r) => r.ms).sort((a, b) => a - b)
  const statuses = {}
  for (const r of results) statuses[r.status] = (statuses[r.status] || 0) + 1
  const row = {
    scenario: name,
    requests: results.length,
    seconds: Number(seconds.toFixed(2)),
    perSecond: Math.round(results.length / seconds),
    p50: Math.round(percentile(lat, 50)),
    p95: Math.round(percentile(lat, 95)),
    p99: Math.round(percentile(lat, 99)),
    max: Math.round(lat[lat.length - 1] || 0),
    statuses: Object.entries(statuses).map(([k, v]) => `${k}:${v}`).join(' '),
  }
  console.log(`\n${name}: ${row.requests} requests in ${row.seconds}s = ${row.perSecond}/s, latency ms p50 ${row.p50}, p95 ${row.p95}, p99 ${row.p99}, max ${row.max}, statuses ${row.statuses}\n`)
  return row
}

const pay = (studentId, branchId, key = randomUUID()) => async () => {
  const r = await call('POST', `/students/${studentId}/payments`, { branchId, amount: PAY, idempotencyKey: key })
  return { ...r, studentId, receiptNo: r.data?.receiptNo, paymentId: r.data?.id }
}

async function admit(branchId, programId, courseId, name) {
  const d = await mustCall('POST', '/students', {
    branchId, programId, name, mobile: '01712345678', courseIds: [courseId], discountPercent: 0,
  })
  return d.student.id
}

async function createProgram(name, fee) {
  const { id } = await mustCall('POST', '/programs', { name, courses: [{ name: 'Course', fee }] })
  const program = (await mustCall('GET', '/programs')).find((p) => p.id === id)
  return { programId: id, courseId: program.courses[0].id }
}

async function studentAccount(id) {
  const d = await mustCall('GET', `/students/${id}`)
  const live = d.payments.filter((p) => !p.reversedAt).reduce((sum, p) => sum + p.amount, 0)
  return { ...d.student, livePaymentsTotal: live }
}

async function verifyAccounts(ids, expectedPaid) {
  let bad = 0
  for (const id of ids) {
    const s = await studentAccount(id)
    const ok = s.paid <= s.payable && s.due === s.payable - s.paid && s.paid === s.livePaymentsTotal &&
      (expectedPaid === undefined || s.paid === expectedPaid(id))
    if (!ok) { bad++; console.log('  bad account', JSON.stringify(s)) }
  }
  return bad
}

async function verifyReceipts(branchId, branchCode, expectedCount, label) {
  const today = new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Dhaka' }).format(new Date())
  const report = await mustCall('GET', `/branches/${branchId}/collections?date=${today}`)
  const numbers = report.payments.map((p) => p.receiptNo)
  const serials = numbers.map((n) => Number(n.slice(3))).sort((a, b) => a - b)
  const contiguous = serials.every((s, i) => s === i + 1)
  const prefixOk = numbers.every((n) => n.length === 10 && n.startsWith(String(branchCode).padStart(3, '0')))
  check(`${label}: ${expectedCount} receipts, numbered 1..${expectedCount} with no gaps or repeats`,
    numbers.length === expectedCount && new Set(numbers).size === numbers.length && contiguous && prefixOk,
    `found ${numbers.length}, distinct ${new Set(numbers).size}`)
  return report
}

console.log(`Load test against ${API}`)
console.log(`${STUDENTS} students x ${PER_STUDENT} payments, ${HOT_REQUESTS} requests on one student, concurrency ${CONCURRENCY}\n`)

// ---- setup: a new branch, so receipt numbers start at 1 ----
const existing = await mustCall('GET', '/branches')
const used = new Set(existing.map((b) => b.code))
let code = 1
while (used.has(code) && code <= 999) code++
if (code > 999) { console.error('All 999 branch codes are used.'); process.exit(2) }
const stamp = Date.now()
const branch = await mustCall('POST', '/branches', { name: `Load test ${stamp}`, code })
const normal = await createProgram(`Load program ${stamp}`, FEE)
const hot = await createProgram(`Load hot program ${stamp}`, HOT_FEE)

const setupStart = performance.now()
const studentIds = await runPool(Array.from({ length: STUDENTS }, (_, i) => () => admit(branch.id, normal.programId, normal.courseId, `Load student ${i}`)), 10)
const hotStudent = await admit(branch.id, hot.programId, hot.courseId, 'Hot student')
const dupStudent = await admit(branch.id, normal.programId, normal.courseId, 'Double click student')
console.log(`Setup: branch code ${code}, ${STUDENTS + 2} students admitted in ${((performance.now() - setupStart) / 1000).toFixed(1)}s\n`)

const rows = []
let accepted = 0

// ---- 1. many students paying at once ----
const mixed = []
for (let round = 0; round < PER_STUDENT; round++) for (const id of studentIds) mixed.push(pay(id, branch.id))
let t = performance.now()
const r1 = await runPool(mixed, CONCURRENCY)
rows.push(summarise('1. Many students paying at once', r1, (performance.now() - t) / 1000))
const ok1 = r1.filter((r) => r.status === 201).length
accepted += ok1
const maxPerStudent = FEE / PAY
check('1. Only 201 and 422 answers (no errors, no timeouts)', r1.every((r) => r.status === 201 || r.status === 422),
  rows.at(-1).statuses)
check(`1. Each student was charged exactly ${Math.min(maxPerStudent, PER_STUDENT)} payments`,
  ok1 === STUDENTS * Math.min(maxPerStudent, PER_STUDENT), `${ok1} accepted`)
check('1. No student paid more than the due', (await verifyAccounts(studentIds, () => Math.min(FEE, PER_STUDENT * PAY))) === 0)

// ---- 2. one student, many cashiers ----
const hotTasks = Array.from({ length: HOT_REQUESTS }, () => pay(hotStudent, branch.id))
t = performance.now()
const r2 = await runPool(hotTasks, Math.max(CONCURRENCY, 50))
rows.push(summarise('2. One student, many cashiers at once', r2, (performance.now() - t) / 1000))
const ok2 = r2.filter((r) => r.status === 201).length
accepted += ok2
const hotExpected = Math.min(HOT_FEE / PAY, HOT_REQUESTS)
check('2. Only 201 and 422 answers', r2.every((r) => r.status === 201 || r.status === 422), rows.at(-1).statuses)
check(`2. Exactly ${hotExpected} payments accepted, never more than the due`, ok2 === hotExpected, `${ok2} accepted`)
check('2. The hot student paid exactly what was accepted',
  (await verifyAccounts([hotStudent], () => hotExpected * PAY)) === 0)

// ---- 3. the same request sent many times (double click) ----
const key = randomUUID()
const DUP = 50
t = performance.now()
const r3 = await runPool(Array.from({ length: DUP }, () => pay(dupStudent, branch.id, key)), DUP)
rows.push(summarise('3. Same request sent 50 times (double click)', r3, (performance.now() - t) / 1000))
const created = r3.filter((r) => r.status === 201).length
accepted += created
check('3. All answers were successful', r3.every((r) => r.status === 200 || r.status === 201), rows.at(-1).statuses)
check('3. Exactly one payment was created', created === 1 && new Set(r3.map((r) => r.paymentId)).size === 1,
  `${created} created, ${new Set(r3.map((r) => r.paymentId)).size} distinct payment ids`)
check('3. The student was charged once', (await verifyAccounts([dupStudent], () => PAY)) === 0)

// ---- receipt numbers across all of it ----
const report = await verifyReceipts(branch.id, code, accepted, 'All payments')

// ---- 4. reversals: each payment reversed 3 times at once ----
const toReverse = report.payments.slice(0, 30)
const paymentIds = []
for (const id of [...studentIds, hotStudent, dupStudent]) {
  const d = await mustCall('GET', `/students/${id}`)
  for (const p of d.payments) paymentIds.push(p.id)
  if (paymentIds.length >= toReverse.length) break
}
const targets = paymentIds.slice(0, 30)
const reversals = []
for (const id of targets) for (let i = 0; i < 3; i++) {
  reversals.push(async () => ({ ...(await call('POST', `/payments/${id}/reversal`, { reason: 'Load test' })), id }))
}
t = performance.now()
const r4 = await runPool(reversals, CONCURRENCY)
rows.push(summarise('4. Each of 30 payments reversed 3 times at once', r4, (performance.now() - t) / 1000))
const perPayment = new Map()
for (const r of r4) perPayment.set(r.id, [...(perPayment.get(r.id) || []), r.status])
const onceEach = [...perPayment.values()].every((s) => s.filter((x) => x === 201).length === 1 && s.filter((x) => x === 409).length === 2)
check('4. Every payment was reversed exactly once (1 x 201, 2 x 409)', onceEach, rows.at(-1).statuses)
const allIds = [...studentIds, hotStudent, dupStudent]
check('4. Every account still adds up after the reversals', (await verifyAccounts(allIds)) === 0)
const after = await mustCall('GET', `/branches/${branch.id}/collections?date=${new Intl.DateTimeFormat('en-CA', { timeZone: 'Asia/Dhaka' }).format(new Date())}`)
check('4. The report shows 30 reversals and the receipt numbers are unchanged',
  after.reversalsCount === targets.length && after.paymentsCount === accepted, `${after.reversalsCount} reversals, ${after.paymentsCount} payments`)

// ---- summary ----
const failed = checks.filter((c) => !c.ok)
console.log(`\n${failed.length === 0 ? 'RESULT: ALL ' + checks.length + ' CHECKS PASSED' : 'RESULT: ' + failed.length + ' OF ' + checks.length + ' CHECKS FAILED'}\n`)
console.log('--- paste into README ---')
console.log(`Machine: ${os.cpus()[0].model.trim()}, ${os.cpus().length} threads, ${Math.round(os.totalmem() / 2 ** 30)} GB RAM, ${os.platform()}, Node ${process.version}, concurrency ${CONCURRENCY}\n`)
console.log('| Scenario | Requests | Seconds | Req/s | p50 ms | p95 ms | p99 ms | Max ms | Statuses |')
console.log('|---|---|---|---|---|---|---|---|---|')
for (const r of rows) console.log(`| ${r.scenario} | ${r.requests} | ${r.seconds} | ${r.perSecond} | ${r.p50} | ${r.p95} | ${r.p99} | ${r.max} | ${r.statuses} |`)
process.exit(failed.length === 0 ? 0 : 1)