import { Route, Routes } from 'react-router-dom'
import { ConnectionsScreen } from './ConnectionsScreen'
import { DayScreen } from './DayScreen'
import { LandingScreen } from './LandingScreen'
import { MonthScreen } from './MonthScreen'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { SignedInLayout } from './SignedInLayout'
import { SignInScreen } from './SignInScreen'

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
        <Route path={paths.connections} element={<ConnectionsScreen />} />
        <Route path="*" element={<NotFound />} />
      </Route>
    </Routes>
  )
}
