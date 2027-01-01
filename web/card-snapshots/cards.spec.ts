import { expect, test, type Page } from '@playwright/test'
import { readdirSync, readFileSync } from 'node:fs'
import { fileURLToPath, pathToFileURL } from 'node:url'

const golden = fileURLToPath(
  new URL(
    '../../src/Modules/Learning/PromptCards.Learning.UnitTests/Golden',
    import.meta.url,
  ),
)
const cardPage = new URL('../dist-card-renderer/card.html', import.meta.url)
const fonts = fileURLToPath(new URL('fonts.css', import.meta.url))
const image = pathToFileURL(
  fileURLToPath(new URL('../public/icon-192.png', import.meta.url)),
)
const media = { '0197d1c2-0000-7000-8000-000000000001': image.href }

const files = ['Cards', 'Markdown'].flatMap((folder) =>
  readdirSync(`${golden}/${folder}`)
    .filter((file) => file.endsWith('.html'))
    .map((file) => ({
      name: `${folder}-${file.replace('.html', '')}`.toLowerCase(),
      html: readFileSync(`${golden}/${folder}/${file}`, 'utf8'),
    })),
)

for (const colorScheme of ['light', 'dark'] as const) {
  test.describe(colorScheme, () => {
    test.use({ colorScheme })

    for (const { name, html } of files) {
      test(name, async ({ page }) => {
        await page.goto(cardPage.href)
        await show(page, html)

        await expect(page).toHaveScreenshot(`${name}-${colorScheme}.png`, {
          fullPage: true,
          stylePath: fonts,
        })
      })
    }
  })
}

async function show(page: Page, html: string) {
  await page.evaluate(
    async ([content, urls]) => {
      window.PromptCards.render(content, urls)
      await document.fonts.ready
      await Promise.all(
        Array.from(document.images, (shown) => shown.decode().catch(() => {})),
      )
    },
    [html, media] as const,
  )
}
