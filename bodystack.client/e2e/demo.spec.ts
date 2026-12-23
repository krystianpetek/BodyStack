import { expect, test, type Page } from '@playwright/test'

/** Yesterday is over, so unlike today it always has every number. */
async function openYesterday(page: Page) {
  const heading = page.getByRole('heading', { level: 1 })
  const today = await heading.textContent()

  await page.getByRole('link', { name: 'Previous day' }).click()
  await expect(heading).not.toHaveText(today!)
  await expect(page.getByRole('heading', { name: /kcal burned/ })).toBeVisible()
}

test.beforeEach(async ({ page }) => {
  await page.goto('/')
  await page.getByRole('button', { name: 'Open the demo' }).click()
  await expect(page.getByRole('contentinfo').getByText('You are viewing sample data.')).toBeVisible()
})

test('shows a day as stacks and as a sentence, and goes to the day before', async ({ page }) => {
  await openYesterday(page)

  await page.getByRole('button', { name: 'Sentence' }).click()
  await page.getByRole('button', { name: /kcal burned/ }).click()
  await expect(page.getByText('Resting')).toBeVisible()
})

test('recalculates a month and follows the progress', async ({ page }) => {
  await page.getByRole('link', { name: 'Month', exact: true }).click()
  await page.getByRole('link', { name: 'Previous month' }).click()
  await expect(page.getByText(/Balance for the whole month/)).toBeVisible()

  await page.getByRole('button', { name: 'Recalculate month' }).click()
  await expect(page.getByRole('progressbar', { name: /Days recalculated: \d+ of \d+/ })).toBeVisible()
  await expect(page.getByText('The month is up to date.')).toBeVisible({ timeout: 20_000 })
})

test('explains where a number comes from, with the keyboard alone', async ({ page }) => {
  await openYesterday(page)
  const total = page.getByRole('heading', { name: /kcal burned/ }).getByRole('link')
  const burned = (await total.textContent())!.trim()

  await total.focus()
  await page.keyboard.press('Enter')
  await expect(page).toHaveURL(/\?number=burned$/)
  await expect(page.getByRole('heading', { name: /The watch recorded .* of movement/ })).toBeFocused()

  const result = page.getByRole('button', { name: /Result/ })
  await result.focus()
  await page.keyboard.press('Space')
  await expect(page.getByRole('heading', { level: 2 })).toContainText(burned.replace(/\s/, '\u00a0'))

  await page.goBack()
  await expect(total).toBeFocused()
})

test('keeps every name whole on a phone', async ({ page }) => {
  await openYesterday(page)

  for (const width of [320, 360, 390, 430]) {
    await page.setViewportSize({ width, height: 800 })
    const cut = await page.locator('section button:not([aria-hidden]) > span').evaluateAll(names =>
      names.filter(name => name.scrollHeight > name.clientHeight + 1).map(name => name.textContent),
    )
    expect(cut, `names cut off at ${width} px`).toEqual([])
    expect(await page.locator('html').evaluate(html => html.scrollWidth)).toBeLessThanOrEqual(width)
  }
})

test('leaves the demo from the note at the bottom', async ({ page }) => {
  await page.getByRole('contentinfo').getByRole('button', { name: 'Leave the demo' }).click()
  await expect(page).toHaveURL('/')

  await page.goto('/days')
  await expect(page).toHaveURL('/sign-in')
  await expect(page.locator('body')).not.toContainText(/demo|sample/i)
})
