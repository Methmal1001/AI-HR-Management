// Display helpers (auto-imported by Nuxt). All HR times are Sri Lankan local time (Asia/Colombo).

const TZ = 'Asia/Colombo'
const MONTHS = ['January', 'February', 'March', 'April', 'May', 'June', 'July', 'August', 'September', 'October', 'November', 'December']

/** "2026-12-07" → "7 Dec 2026". Parsed as a calendar date, so no time-zone shift. */
export function fmtDate(value: string | null | undefined): string {
  if (!value) return '—'
  const [y, m, d] = value.slice(0, 10).split('-').map(Number)
  if (!y || !m || !d) return value
  return `${d} ${MONTHS[m - 1]!.slice(0, 3)} ${y}`
}

/** ISO timestamp with offset → "7 Dec 2026, 09:13" in Asia/Colombo. */
export function fmtDateTime(value: string | null | undefined): string {
  if (!value) return '—'
  return new Intl.DateTimeFormat('en-GB', {
    timeZone: TZ, day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit', hour12: false,
  }).format(new Date(value))
}

/** "09:05:30.0000000" → "09:05:30". */
export function fmtTime(value: string | null | undefined): string {
  if (!value) return '—'
  return value.slice(0, 8)
}

/** 495 → "8h 15m". */
export function fmtMinutes(value: number | null | undefined): string {
  if (value === null || value === undefined) return '—'
  const h = Math.floor(value / 60)
  const m = value % 60
  return h ? `${h}h ${String(m).padStart(2, '0')}m` : `${m}m`
}

const lkr = new Intl.NumberFormat('en-LK', { minimumFractionDigits: 2, maximumFractionDigits: 2 })

/** 125000 → "125,000.00" (LKR). */
export function fmtMoney(value: number | null | undefined): string {
  return value === null || value === undefined ? '—' : lkr.format(value)
}

export function fmtNumber(value: number | null | undefined, digits = 0): string {
  return value === null || value === undefined ? '—' : value.toLocaleString('en-LK', { maximumFractionDigits: digits })
}

export function monthName(month: number): string {
  return MONTHS[month - 1] ?? String(month)
}

export function fmtPeriod(year: number, month: number): string {
  return `${monthName(month)} ${year}`
}

/** Adds days to a "yyyy-MM-dd" date string. */
export function addDays(date: string, days: number): string {
  const [y, m, d] = date.split('-').map(Number)
  const dt = new Date(Date.UTC(y!, m! - 1, d! + days))
  return dt.toISOString().slice(0, 10)
}
