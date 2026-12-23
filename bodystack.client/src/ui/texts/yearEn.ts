import type { yearPl } from './yearPl'

export const yearEn: typeof yearPl = {
  loading: 'Loading the year…',
  choose: 'Which year to show',
  lastMonths: 'Last 12 months',
  average: 'Average of the complete days: {{eaten}} eaten, {{burned}} burned.',
  help: 'Point at a day to read it. Clicking opens the whole day.',
  helpTouch: 'Tap a day to read it. A second tap opens the whole day.',
  open: 'Open this day',
  picture: 'Days from {{from}} to {{to}}',
  empty: 'There is no data here yet',
  emptyHelp: 'Connect Fitatu and Suunto, then start the history import on the connections page.',
  filters: {
    label: 'Which days to highlight',
    all: 'All',
    deficit: 'Deficit',
    surplus: 'Surplus',
    longRuns: 'Runs over 15 km',
    gaps: 'Gaps',
  },
  legend: {
    eaten: 'eaten',
    burned: 'burned',
    longRun: 'burned on a day with a run over 15 km',
    gap: 'no data',
  },
  poster: {
    title: 'Poster',
    help: 'The year in a large size, to download or to hang on a wall. It has no calorie numbers, email address or anything else about you.',
    download: 'Download a PNG picture',
    drawing: 'Drawing…',
    failed: 'The picture could not be drawn. Try again, or print it instead.',
    print: 'Print {{paper}}',
    counts: 'Days with a deficit: {{deficit}}, with a surplus: {{surplus}}, with a run over 15 km: {{longRuns}}, with a gap: {{gaps}}.',
    demo: 'Made-up data from the demo',
  },
}
