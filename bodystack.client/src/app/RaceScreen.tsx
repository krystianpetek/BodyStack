import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { useEffect, useRef, useState } from 'react'
import { Navigate, useNavigate, useParams, useSearchParams } from 'react-router-dom'
import { saveWeight } from '../api/bodyStackApi'
import { ApiError, problemOf } from '../api/client'
import {
  addRace,
  deleteRace,
  getPlannedRaces,
  getRacePlan,
  getRaces,
  isSamePlan,
  maxGpxBytes,
  readGpx,
  saveRacePlan,
  setPlannedRace,
  movePlannedDate,
  type Race,
  type RacePlan,
  type RacePlanView,
} from '../api/races'
import { NewRacePage } from '../ui/race/NewRacePage'
import { PlannedRaces } from '../ui/race/PlannedRaces'
import { NoRace, RacePage, type Sending } from '../ui/race/RacePage'
import { ProblemMessage } from '../ui/shared/ProblemMessage'
import { useTexts } from '../ui/texts'
import { NotFound } from './NotFound'
import { paths } from './paths'
import { followUpdates, planKey, refetchChanged, toLoadable, watchCheckKey, weightsKey } from './queries'
import { usePageTitle } from './usePageTitle'
import { useSignedInAccount } from './useSignedInAccount'

const racesKey = ['races']
const plannedKey = ['plannedRaces']

function usePlannedRaces(enabled = true) {
  return useQuery({ queryKey: plannedKey, queryFn: ({ signal }) => getPlannedRaces(signal), enabled, ...followUpdates })
}

/** While a slider moves, the server is asked at most this often. */
const waitMilliseconds = 120

/** `/races` is always the next race, or the last one when all are over. */
export function RaceScreen() {
  const { t, language } = useTexts()
  const { today } = useSignedInAccount()
  const { race: id } = useParams()
  const races = toLoadable(
    useQuery({
      queryKey: [...racesKey, language],
      queryFn: ({ signal }) => getRaces(language, signal),
      placeholderData: keepPreviousData,
    }),
  )
  usePageTitle(t('race.title'))

  if (races.status === 'loading') return <p role="status">{t('race.loading')}</p>
  if (races.status === 'failed') return <ProblemMessage problem={races.problem} onRetry={races.onRetry} />

  const race = id
    ? races.data.find(one => one.id === id)
    : (races.data.find(one => one.date >= today) ?? races.data.at(-1))
  if (race) return <PlannedRace key={race.id} race={race} races={races.data} />
  return id ? (
    <NotFound />
  ) : (
    <NoRace>
      <FromIntervals races={races.data} />
    </NoRace>
  )
}

/** The page works without these, so it says nothing when they cannot be read. */
function FromIntervals({ races }: { races: Race[] }) {
  const { isDemo } = useSignedInAccount()
  const client = useQueryClient()
  const planned = usePlannedRaces(!isDemo)
  const deciding = useMutation({
    mutationFn: (decide: () => Promise<void>) => decide(),
    onSettled: () =>
      Promise.all([refetchChanged(client, plannedKey), refetchChanged(client, racesKey), refetchChanged(client, planKey)]),
  })

  return (
    <PlannedRaces
      planned={planned.data?.races ?? []}
      races={races}
      deciding={sending(deciding)}
      onSetRace={(id, raceId) => deciding.mutate(() => setPlannedRace(id, raceId))}
      onUseDate={id => deciding.mutate(() => movePlannedDate(id))}
    />
  )
}

function PlannedRace({ race, races }: { race: Race; races: Race[] }) {
  const { isDemo, today } = useSignedInAccount()
  const client = useQueryClient()
  const navigate = useNavigate()
  const [tried, setTried] = useState<Partial<RacePlan>>({})
  const asked = useCalmed(tried)
  const view = useQuery({
    queryKey: [...planKey, race.id, asked],
    queryFn: ({ signal }) => getRacePlan(race.id, asked, signal),
    ...followUpdates,
    placeholderData: keepPreviousData,
  })

  const saving = useMutation({
    mutationFn: (plan: RacePlan) => saveRacePlan(race.id, plan),
    // One after another, because the last save has to be the one that stays.
    scope: { id: `plan of ${race.id}` },
    onSuccess: async (_, saved) => {
      // Answers from before the save would show an earlier plan as the saved one, also those still on their way.
      await client.cancelQueries({ queryKey: planKey })
      client.removeQueries({ queryKey: planKey, type: 'inactive' })
      // The save is certain now, even if asking again fails.
      client.setQueriesData<RacePlanView>(
        { queryKey: [...planKey, race.id] },
        view => view && { ...view, isSaved: isSamePlan(view.plan, saved) },
      )
      await client.invalidateQueries({ queryKey: planKey })
    },
  })
  const weighing = useMutation({
    mutationFn: (kilograms: number) => saveWeight({ date: today, kg: kilograms }),
    onSuccess: async () => {
      await refetchChanged(client, planKey)
      void refetchChanged(client, weightsKey)
      void refetchChanged(client, watchCheckKey)
    },
  })
  const deleting = useMutation({
    mutationFn: () => deleteRace(race.id),
    onSuccess: async () => {
      await navigate(paths.races, { replace: true })
      await client.invalidateQueries({ queryKey: racesKey })
      await client.invalidateQueries({ queryKey: plannedKey })
    },
  })

  return (
    <RacePage
      races={races}
      race={race}
      today={today}
      isDemo={isDemo}
      view={toLoadable(view)}
      tried={tried}
      onTry={changes => {
        saving.reset()
        setTried(current => ({ ...current, ...changes }))
      }}
      onChoose={id => void navigate(paths.race(id))}
      saving={sending(saving)}
      onSave={saving.mutate}
      deleting={sending(deleting)}
      onDelete={() => deleting.mutate()}
      weighing={sending(weighing)}
      onWeigh={weighing.mutate}
    >
      <FromIntervals races={races} />
    </RacePage>
  )
}

export function NewRaceScreen() {
  const { t } = useTexts()
  const { isDemo } = useSignedInAccount()
  const client = useQueryClient()
  const navigate = useNavigate()
  const plannedId = useSearchParams()[0].get('planned')
  const planned = usePlannedRaces(!isDemo && plannedId !== null)
  usePageTitle(t('race.form.title'))

  const reading = useMutation({
    mutationFn: async (file: File) => {
      // The server would refuse it too, but only after all of it was sent.
      if (file.size > maxGpxBytes) throw new ApiError({ code: 'gpx_too_large' })
      return readGpx(file)
    },
  })
  const adding = useMutation({
    mutationFn: addRace,
    onSuccess: async ({ id }) => {
      await client.invalidateQueries({ queryKey: racesKey })
      await navigate(paths.race(id), { replace: true })
      await client.invalidateQueries({ queryKey: plannedKey })
    },
  })

  if (isDemo) return <Navigate to={paths.races} replace />
  // The form is filled in once, so it waits for what to fill in. Without it, the form still works.
  if (plannedId !== null && planned.isPending) return <p role="status">{t('race.planned.loading')}</p>
  return (
    <NewRacePage
      planned={planned.data?.races.find(({ id }) => id === plannedId)}
      adding={sending(adding)}
      onAdd={adding.mutate}
      route={reading.data ?? null}
      reading={sending(reading)}
      onRead={reading.mutate}
    />
  )
}

function sending({ isPending, error }: { isPending: boolean; error: Error | null }): Sending {
  return { isSending: isPending, problem: error && problemOf(error) }
}

/** Follows a value that changes quickly, but not at every step. The last value always arrives. */
function useCalmed<T>(value: T): T {
  const [calmed, setCalmed] = useState(value)
  const latest = useRef(value)
  const timer = useRef<ReturnType<typeof setTimeout>>(undefined)

  useEffect(() => {
    latest.current = value
    timer.current ??= setTimeout(() => {
      timer.current = undefined
      setCalmed(latest.current)
    }, waitMilliseconds)
  }, [value])

  useEffect(
    () => () => {
      clearTimeout(timer.current)
      timer.current = undefined
    },
    [],
  )
  return calmed
}
