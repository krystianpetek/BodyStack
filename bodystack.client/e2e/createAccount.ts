import { execFileSync } from 'node:child_process'
import { randomUUID } from 'node:crypto'

/** Runs once, after the server has started. Accounts can only be made with this command. */
export default function createAccount() {
  process.env.E2E_EMAIL = `${randomUUID()}@example.com`
  process.env.E2E_PASSWORD = randomUUID()

  execFileSync(
    'dotnet',
    [
      ...['run', '--project', '../BodyStack.Server', '--no-launch-profile', '--no-build', '--'],
      ...['create-account', '--email', process.env.E2E_EMAIL],
    ],
    { input: process.env.E2E_PASSWORD },
  )
}
