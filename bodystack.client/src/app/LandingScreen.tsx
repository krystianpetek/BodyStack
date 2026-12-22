import { LandingPage } from '../ui/landing/LandingPage'
import { useTexts } from '../ui/texts'
import { useAccount } from './queries'
import { useOpenDemo } from './useOpenDemo'
import { usePageTitle } from './usePageTitle'

export function LandingScreen() {
  const { t } = useTexts()
  const { data: account } = useAccount()
  const demo = useOpenDemo()
  usePageTitle(t('landing.title'))

  return <LandingPage hasOwnAccount={account?.isDemo === false} {...demo} />
}
