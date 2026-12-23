import { Route, Routes } from 'react-router-dom'
import { CheckScreen } from './CheckScreen'
import { ConnectionsScreen } from './ConnectionsScreen'
import { DayScreen } from './DayScreen'
import { LandingScreen } from './LandingScreen'
import { MonthScreen } from './MonthScreen'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { NewRaceScreen, RaceScreen } from './RaceScreen'
import { SignedInLayout } from './SignedInLayout'
import { SignInScreen } from './SignInScreen'
import { WatchScreen } from './WatchScreen'
import { YearScreen } from './YearScreen'

export function App() {
  return (
    <Routes>
      <Route path={paths.home} element={<LandingScreen />} />
      <Route path={paths.signIn} element={<SignInScreen />} />
      <Route element={<SignedInLayout />}>
        <Route path={paths.days} element={<DayScreen />} />
        <Route path={paths.day(':date')} element={<DayScreen />} />
        <Route path={paths.months} element={<MonthScreen />} />
        <Route path={paths.month(':month')} element={<MonthScreen />} />
        <Route path={paths.years} element={<YearScreen />} />
        <Route path={paths.year(':year')} element={<YearScreen />} />
        <Route path={paths.races} element={<RaceScreen />} />
        <Route path={paths.newRace} element={<NewRaceScreen />} />
        <Route path={paths.race(':race')} element={<RaceScreen />} />
        <Route path={paths.check} element={<CheckScreen />} />
        <Route path="/check/:cause/:effect" element={<CheckScreen />} />
        <Route path={paths.watch} element={<WatchScreen />} />
        <Route path="/check/watch/:weeks" element={<WatchScreen />} />
        <Route path={paths.connections} element={<ConnectionsScreen />} />
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  )
}
