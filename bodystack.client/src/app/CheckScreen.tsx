import { Navigate, useNavigate, useParams } from 'react-router-dom'
import { QuestionPage } from '../ui/check/QuestionPage'
import type { NightQuestion } from '../api/contract'
import { useTexts } from '../ui/texts'
import { questionOf } from './checkAddress'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { toLoadable, useNightCheck } from './queries'
import { usePageTitle } from './usePageTitle'

const firstQuestion: NightQuestion = { cause: 'deficit', effect: 'hrv' }

/** `/check` leads to a question, so that every answer has an address to share. */
export function CheckScreen() {
  const { cause, effect } = useParams()
  const question = questionOf(cause, effect)

  if (cause === undefined) return <Navigate to={paths.question(firstQuestion)} replace />
  return question ? <Question question={question} /> : <NotFound />
}

function Question({ question }: { question: NightQuestion }) {
  const { t } = useTexts()
  const navigate = useNavigate()
  const check = useNightCheck(question)
  const causeText = t(`check.causes.${question.cause}`)
  usePageTitle(`${t('check.does')} ${causeText} ${t('check.change')} ${t(`check.effects.${question.effect}`)}?`)

  return (
    <QuestionPage
      question={question}
      check={toLoadable(check)}
      isUpdating={check.isPlaceholderData}
      onAsk={next => void navigate(paths.question(next))}
    />
  )
}
