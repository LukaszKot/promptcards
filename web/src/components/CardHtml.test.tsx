import { render } from '@testing-library/react'
import { expect, test } from 'vitest'
import CardHtml from './CardHtml'

const id = '0197d1c2-0000-7000-8000-000000000001'
const math = '<p><span class="math">\\(x^2\\)</span></p>'
const image = `<p><img src="media:${id}" alt="A cat"></p>`

test('a card is shown with its math rendered', () => {
  const { container } = render(<CardHtml html={math} />)

  expect(container.querySelector('.card-content math')).not.toBeNull()
})

test('other HTML replaces the card', () => {
  const { container, rerender } = render(<CardHtml html={math} />)

  rerender(<CardHtml html="<p>dog</p>" />)

  expect(container.textContent).toBe('dog')
})

test('an image appears once its URL is known', () => {
  const { container, rerender } = render(<CardHtml html={image} />)

  rerender(
    <CardHtml html={image} media={{ [id]: 'https://blob.example.test/a' }} />,
  )

  expect(container.querySelector('img')!.src).toBe(
    'https://blob.example.test/a',
  )
})
