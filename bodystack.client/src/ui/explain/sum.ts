/** "422 + 1316 + 1565 = 3303". Null when there is nothing to add. */
export function sum(parts: string[], total: string): string | null {
  return parts.length > 1 ? `${parts.join(' + ')} = ${total}` : null
}
