import type { DayView } from '../../api/contract'

/** A made-up day for the landing page, so it works without the server. */
export const exampleDay: DayView = {
  date: '2026-12-21',
  state: 'complete',
  missing: [],
  asOf: null,
  eaten: {
    kcal: 2640,
    protein: 148,
    fat: 84,
    carbohydrate: 322,
    fiber: 34,
    sugars: 71,
    salt: 5.2,
    meals: [
      { key: 'breakfast', name: 'Śniadanie', kcal: 520, items: [] },
      { key: 'second_breakfast', name: 'II śniadanie', kcal: 310, items: [] },
      { key: 'dinner', name: 'Obiad', kcal: 780, items: [] },
      { key: 'snack', name: 'Przekąska', kcal: 240, items: [] },
      { key: 'supper', name: 'Kolacja', kcal: 790, items: [] },
    ],
  },
  burned: {
    kcal: 3310,
    resting: 1720,
    dailyMovement: 610,
    workouts: [
      {
        id: 'example-run',
        type: 'running',
        startTime: '2026-12-21T17:10:00+01:00',
        durationSeconds: 4500,
        kcal: 980,
        distanceMeters: 14200,
        ascentMeters: 96,
        avgHeartRate: 151,
      },
    ],
  },
  sleep: { seconds: 27600, nightSeconds: 27600, napSeconds: 0 },
  recentNights: [
    { date: '2026-12-15', seconds: 26100 },
    { date: '2026-12-16', seconds: 25440 },
    { date: '2026-12-17', seconds: 28020 },
    { date: '2026-12-18', seconds: 24900 },
    { date: '2026-12-19', seconds: 26760 },
    { date: '2026-12-20', seconds: 29700 },
    { date: '2026-12-21', seconds: 27600 },
  ],
  balance: -670,
}
