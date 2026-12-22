import { repositoryUrl } from '../../app/paths'
import type { NumberName } from './numbers'

/** Where the rule behind each number lives in the repository, and the test that guards it. */
export const rules: Record<NumberName, { rule: string; test: string }> = {
  eaten: {
    rule: 'BodyStack.Server/Domain/Days/EatenCalculator.cs',
    test: 'BodyStack.Server.Tests/Domain/Days/EatenCalculatorTests.cs',
  },
  burned: {
    rule: 'BodyStack.Server/Domain/Days/BurnedCalculator.cs',
    test: 'BodyStack.Server.Tests/Domain/Days/BurnedCalculatorTests.cs',
  },
  sleep: {
    rule: 'BodyStack.Server/Domain/Days/SleepTotals.cs',
    test: 'BodyStack.Server.Tests/Domain/Days/SleepTotalsTests.cs',
  },
  balance: {
    rule: 'BodyStack.Server/Domain/Days/Day.cs',
    test: 'BodyStack.Server.Tests/Domain/Days/DayTests.cs',
  },
}

/** The commit this build was made from, so the link shows the code that is running and not a later one. */
const commit = import.meta.env.VITE_COMMIT || 'main'

export function sourceUrl(path: string): string {
  return `${repositoryUrl}/blob/${commit}/${path}`
}
