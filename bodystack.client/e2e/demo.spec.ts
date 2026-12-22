import { expect, test } from '@playwright/test'

test.beforeEach(async ({ page }) => {
  await page.goto('/')
  await page.getByRole('button', { name: 'Open the demo' }).click()
  await expect(page.getByText('You are viewing a demo with made-up data.')).toBeVisible()
})

test('shows a day as stacks and as a sentence, and goes to the day before', async ({ page }) => {
  const heading = page.getByRole('heading', { level: 1 })
  const today = await heading.textContent()

  await page.getByRole('link', { name: 'Previous day' }).click()
  await expect(heading).not.toHaveText(today!)
  await expect(page.getByRole('heading', { name: /kcal burned/ })).toBeVisible()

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
