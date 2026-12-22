import { expect, test, type Page } from '@playwright/test'

async function signIn(page: Page, password: string) {
  await page.getByLabel('Email').fill(process.env.E2E_EMAIL!)
  await page.getByLabel('Password').fill(password)
  await page.getByRole('button', { name: 'Sign in' }).click()
}

test('signs in, goes back to the page that was open, and signs out', async ({ page }) => {
  await page.goto('/connections')
  await signIn(page, process.env.E2E_PASSWORD!)

  await expect(page).toHaveURL('/connections')
  await expect(page.getByRole('heading', { name: 'Fitatu' })).toBeVisible()

  await page.getByRole('button', { name: 'Sign out' }).click()
  await expect(page).toHaveURL('/')

  await page.goto('/connections')
  await expect(page).toHaveURL('/sign-in')
})

test('refuses a wrong password', async ({ page }) => {
  await page.goto('/sign-in')
  await signIn(page, 'not the password')

  await expect(page.getByRole('alert')).toContainText('That email and password do not match')
  await expect(page).toHaveURL('/sign-in')
})
