import { execFileSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'

/** Runs once, after the server has started. */
export default function createSharedAccount() {
  process.env.E2E_PASSWORD = randomUUID()
  process.env.E2E_EMAIL = createAccount(process.env.E2E_PASSWORD)
}

/** Accounts can only be made with this command. */
export function createAccount(password: string): string {
  const email = `${randomUUID()}@example.com`
  execFileSync(
    'dotnet',
    [
      ...['run', '--project', '../BodyStack.Server', '--no-launch-profile', '--no-build', '--'],
      ...['create-account', '--email', email],
    ],
    { input: password },
  )
  return email
}
