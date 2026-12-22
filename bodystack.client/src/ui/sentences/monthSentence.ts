import type { MonthView } from '../../api/contract'
import { isMonthFinished, monthBalance } from '../month/monthSummary'
import { parseDate } from '../shared/dates'
import { createFormat, type Language } from '../texts/format'
import { placeholder, wordings, type Sentence } from './sentence'

export function monthSentence(view: MonthView, language: Language): Sentence {
  const wording = wordings[language]
  const format = createFormat(language)
  const month = parseDate(`${view.month}-01`).getUTCMonth()
  const isFinished = isMonthFinished(view)
  const incomplete = view.days.filter(day => day.state === 'incomplete' && !day.pending).length
  const pending = view.days.filter(day => day.pending).length

  const phrases: Sentence['phrases'] = view.averages
    ? {
        eaten: `${format.kcal(view.averages.eaten)} ${wording.eaten(view.averages.eaten)}`,
        burned: `${format.kcal(view.averages.burned)} ${wording.burned(view.averages.burned)}`,
      }
    : {}

  const clauses = [
    ...(view.averages
      ? [
          wording.monthAverage(
            month,
            isFinished,
            placeholder('eaten'),
            placeholder('burned'),
            view.averages.eaten,
          ),
          wording.monthBalance(isFinished, format.signedKcal(monthBalance(view))),
        ]
      : [wording.monthWithoutAverage(month, isFinished)]),
    incomplete > 0 && wording.incompleteDays(incomplete),
    pending > 0 && wording.pendingDays(pending),
  ]

  return { template: clauses.filter(Boolean).join(' '), phrases }
}
