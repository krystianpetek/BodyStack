import { expect, test, type Page } from '@playwright/test'

async function openDemo(page: Page) {
  await page.goto('/')
  await page.getByRole('button', { name: 'Open the demo' }).click()
  await expect(page).toHaveURL('/days')
}

test('a question has an address of its own, and leads to other answers', async ({ page }) => {
  await openDemo(page)
  await page.goto('/check/deficit/hrv')
  await expect(page.getByText(/^Yes\. After a day with a deficit over 500 kcal, HRV at night was/)).toBeVisible()
  await expect(page.getByText('not proof that one causes the other')).toBeVisible()

  await page.getByLabel('What to check').selectOption({ label: 'a nap' })
  await expect(page).toHaveURL('/check/nap/hrv')
  await expect(page.getByText('Too few nights to answer.')).toBeVisible()

  await page.goBack()
  await expect(page.getByText(/^Yes\./)).toBeVisible()
})

test('judges the watch in the demo, where weights can only be read', async ({ page }) => {
  await openDemo(page)
  await page.goto('/check/watch')

  await expect(page.getByText(/^The watch shows about/)).toBeVisible()
  await page.getByRole('button', { name: 'Correct the watch line' }).click()
  await expect(page.getByRole('img', { name: /Once corrected, the watch line ends at/ })).toBeVisible()

  await page.getByRole('link', { name: '3 wks' }).click()
  await expect(page.getByText('This period is too short to judge the watch.')).toBeVisible()
  await page.getByRole('link', { name: '8 wks' }).click()
  await expect(page.getByText('It takes at least 12 weeks.')).toBeVisible()

  await expect(page.getByRole('heading', { name: 'Latest weigh-ins' })).toBeVisible()
  await expect(page.getByLabel('Weight in kg')).toHaveCount(0)
})

test('enters, changes and deletes a weight, and reads a file after showing it', async ({ page }) => {
  await page.goto('/check/watch')
  await page.getByLabel('Email').fill(process.env.E2E_EMAIL!)
  await page.getByLabel('Password').fill(process.env.E2E_PASSWORD!)
  await page.getByRole('button', { name: 'Sign in' }).click()

  await page.getByLabel('Weight in kg').fill('74.35')
  await page.getByRole('button', { name: 'Save weight' }).click()
  await expect(page.getByText(/^Saved 74\.35/)).toBeVisible()
  await expect(page.getByRole('listitem').filter({ hasText: 'entered by hand' })).toContainText('74.35')

  const day = (daysAgo: number) => new Date(Date.now() - daysAgo * 86_400_000).toISOString().slice(0, 10)
  await page.getByLabel('Choose a CSV file').setInputFiles({
    name: 'pounds.csv',
    mimeType: 'text/csv',
    buffer: Buffer.from(`Date,Weight (lbs)\n${day(12)},165.2\n`),
  })
  await expect(page.getByText('The weights in this file are not in kilograms')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Save these weigh-ins' })).toHaveCount(0)

  await page.getByLabel('Choose a CSV file').setInputFiles({
    name: 'weights.csv',
    mimeType: 'application/vnd.ms-excel',
    buffer: Buffer.from(`date;weight\n${day(12)};75,1\n${day(11)};none\n${day(10)};74,8\n`),
  })
  const preview = page.getByRole('region', { name: 'Read from weights.csv' })
  await expect(preview).toContainText('Numbers of the skipped lines: 3.')
  await preview.getByRole('button', { name: 'Save these weigh-ins' }).click()
  await expect(page.getByText('Weigh-ins saved from the file: 2.')).toBeVisible()

  await page.getByRole('listitem').filter({ hasText: '74.80' }).getByRole('button', { name: /^Delete/ }).click()
  await expect(page.getByText(/^Deleted 74\.80/)).toBeVisible()
  await expect(page.getByRole('listitem').filter({ hasText: 'from a file' })).toHaveCount(1)
})
