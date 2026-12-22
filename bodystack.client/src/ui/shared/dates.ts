/** Dates from the API are calendar dates without a time zone, so they are always handled in UTC. */
export function parseDate(date: string): Date {
  return new Date(`${date}T00:00:00Z`)
}

export function isDate(text: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(text) && addDays(text, 0) === text
}

export function isMonth(text: string): boolean {
  return isDate(`${text}-01`)
}

export function addDays(date: string, days: number): string {
  const result = parseDate(date)
  if (Number.isNaN(result.getTime())) return ''
  result.setUTCDate(result.getUTCDate() + days)
  return result.toISOString().slice(0, 10)
}

export function addMonths(month: string, months: number): string {
  const result = parseDate(`${month}-01`)
  result.setUTCMonth(result.getUTCMonth() + months)
  return result.toISOString().slice(0, 7)
}

/** Reads the clock time as written, so it stays in the person's own time zone. */
export function clockTime(isoTime: string): string {
  return isoTime.slice(11, 16)
}
