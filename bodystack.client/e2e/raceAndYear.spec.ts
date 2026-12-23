import { expect, test as base, type Page } from '@playwright/test'
import { createAccount } from './createAccount'

const test = base.extend<{ newAccount: string }>({
  // Made for every attempt, so that a retry does not find the race and the weight of the attempt before it.
  // Starting the command takes a while, which does not count as time of the test.
  // eslint-disable-next-line no-empty-pattern -- Playwright needs a pattern here, even an empty one.
  newAccount: [async ({}, use) => use(createAccount(process.env.E2E_PASSWORD!)), { timeout: 60_000 }],
})

async function openDemo(page: Page) {
  await page.goto('/')
  await page.getByRole('button', { name: 'Open the demo' }).click()
  await expect(page.getByRole('contentinfo').getByText('You are viewing sample data.')).toBeVisible()
}

async function expectNothingCutOff(page: Page) {
  for (const width of [320, 360, 390, 768]) {
    await page.setViewportSize({ width, height: 800 })
    expect(await page.locator('html').evaluate(html => html.scrollWidth), `at ${width} px`).toBeLessThanOrEqual(width)
  }
}

/** 6 km over a hill, somewhere at sea. Larger than an ordinary request may be. */
function gpx(): Buffer {
  const points = Array.from({ length: 2001 }, (_, index) => {
    const height = 100 + 150 * Math.sin((Math.PI * index) / 2000)
    return `<trkpt lat="${(index * 0.000027).toFixed(6)}" lon="-30.000000"><ele>${height.toFixed(1)}</ele></trkpt>`
  })
  return Buffer.from(
    `<gpx version="1.1" xmlns="http://www.topografix.com/GPX/1/1"><trk><trkseg>${points.join('')}</trkseg></trk></gpx>`,
  )
}

test('plans the fuel for the demo race with the sliders', async ({ page }) => {
  await openDemo(page)
  await page.getByRole('link', { name: 'Race', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Mountain half marathon' })).toBeVisible()
  await expect(page.getByRole('heading', { name: /Fuel will start to run low about \d+\skm in/ })).toBeVisible()

  await page.getByRole('slider', { name: 'Carbohydrate the day before' }).fill('500')
  const gels = page.getByRole('slider', { name: 'Gels on the way' })
  await gels.focus()
  for (let gel = 0; gel < 4; gel++) await page.keyboard.press('ArrowRight')

  await expect(page.getByRole('heading', { name: /Fuel should last to the finish/ })).toBeVisible()
  await expect(page.getByRole('button', { name: 'Save the plan' })).toBeDisabled()
  await expect(page.getByText('The sample plan cannot be saved.')).toBeVisible()
  await expectNothingCutOff(page)
})

test('adds a race from a GPX file, saves its plan and deletes it', async ({ page, newAccount }) => {
  await page.goto('/races')
  await page.getByLabel('Email').fill(newAccount)
  await page.getByLabel('Password').fill(process.env.E2E_PASSWORD!)
  await page.getByRole('button', { name: 'Sign in' }).click()
  await page.getByRole('link', { name: 'Add a race' }).click()

  await page.getByLabel('Name').fill('Island run')
  await page.getByLabel('Date').fill('2099-06-01')
  await page.getByLabel('GPX file').setInputFiles({ name: 'broken.gpx', mimeType: 'application/gpx+xml', buffer: Buffer.from('<gpx><trk>') })
  await expect(page.getByRole('alert')).toContainText('This file cannot be read')
  await page.getByLabel('GPX file').setInputFiles({ name: 'island.gpx', mimeType: 'application/gpx+xml', buffer: gpx() })
  await expect(page.getByText(/Route in the file: 6\skm/)).toBeVisible()
  await page.getByRole('button', { name: 'Add the race' }).click()

  await expect(page.getByRole('heading', { name: 'Island run' })).toBeVisible()
  await page.getByLabel('Weight in kilograms').fill('70.5')
  await page.getByRole('button', { name: 'Save and work it out' }).click()
  await expect(page.getByRole('heading', { name: /Fuel should last/ })).toBeVisible()

  await page.getByRole('slider', { name: 'Gels on the way' }).fill('2')
  await page.getByRole('button', { name: 'Save the plan' }).click()
  await expect(page.getByText('The plan is saved.')).toBeVisible()
  await page.reload()
  await expect(page.getByRole('slider', { name: 'Gels on the way' })).toHaveValue('2')
  await expect(page.getByText('The plan is saved.')).toBeVisible()

  await page.getByRole('button', { name: 'Delete the race' }).click()
  await page.getByRole('button', { name: 'Yes, delete' }).click()
  await expect(page.getByRole('heading', { name: 'You have no races yet' })).toBeVisible()
})

test('walks over the year with the keyboard and opens a day', async ({ page }) => {
  await openDemo(page)
  await page.getByRole('link', { name: 'Year', exact: true }).click()
  const wall = page.getByRole('group', { name: /^Days from/ })
  const focused = () => page.locator('[data-date]:focus').getAttribute('data-date')

  await wall.locator('[tabindex="0"]').focus()
  await page.keyboard.press('Home')
  const first = (await focused())!
  await page.keyboard.press('ArrowDown')
  const below = (await focused())!
  // On a wide screen the line below is the next month.
  expect(below.slice(8)).toBe(first.slice(8))
  expect(below.slice(0, 7) > first.slice(0, 7)).toBe(true)

  await page.setViewportSize({ width: 360, height: 800 })
  await page.keyboard.press('ArrowDown')
  expect(await focused()).toBe(`${below.slice(0, 8)}12`)

  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(new RegExp(`/days/${below.slice(0, 8)}12$`))
})

test('prints the year on one page, and saves it as a picture', async ({ page }) => {
  await openDemo(page)
  await page.goto('/years')
  await page.evaluate('window.print = () => {}')

  for (const [paper, width] of [['A4', 595], ['A3', 842]] as const) {
    await page.getByRole('button', { name: `Print ${paper}` }).click()
    const pdf = (await page.pdf({ preferCSSPageSize: true })).toString('latin1')
    expect(pdf.match(/\/Type \/Page\b/g)).toHaveLength(1)
    expect(Math.round(Number(/MediaBox \[0 0 ([\d.]+)/.exec(pdf)![1]))).toBe(width)
  }

  await page.emulateMedia({ media: 'print' })
  await expect(page.getByRole('navigation').first()).toBeHidden()
  await expect(page.locator('.bodystack-poster')).toBeVisible()
  await page.emulateMedia({ media: null })

  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download as a picture' }).click()
  expect((await download).suggestedFilename()).toMatch(/^bodystack-[\d-]+\.png$/)
  await expectNothingCutOff(page)
})
