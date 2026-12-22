/** Reads what somebody typed, with a comma or a dot. Null when it is not a number in the range. */
export function parseNumber(text: string, min: number, max: number): number | null {
  const typed = text.replace(/\s/g, '').replace(',', '.')
  if (!/^\d+(\.\d+)?$/.test(typed)) return null
  const value = Number(typed)
  return value >= min && value <= max ? value : null
}
