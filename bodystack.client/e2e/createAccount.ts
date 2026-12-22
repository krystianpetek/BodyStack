import { execFileSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'

/**
 * Runs once, after the server has started. Accounts can only be made with this command.
 * The race test has an account of its own, because it starts without the weight that another test enters.
 */
export default function createAccounts() {
  process.env.E2E_PASSWORD = randomUUID()
  process.env.E2E_EMAIL = createAccount(process.env.E2E_PASSWORD)
  process.env.E2E_RACE_EMAIL = createAccount(process.env.E2E_PASSWORD)
}

function createAccount(password: string): string {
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
