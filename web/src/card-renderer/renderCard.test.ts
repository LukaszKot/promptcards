import { describe, expect, test } from 'vitest'
import { renderCard, type CardMedia } from './renderCard'

const id = '0197d1c2-0000-7000-8000-000000000001'

function render(html: string, media?: CardMedia) {
  const element = document.createElement('div')
  renderCard(element, html, media)
  return element
}

test('the card gets the class its styles need', () => {
  expect(render('<p>dog</p>').classList).toContain('card-content')
})

test('a new card replaces the one shown before', () => {
  const element = render('<p>dog</p>')

  renderCard(element, '<p>cat</p>')

  expect(element.textContent).toBe('cat')
})

describe('images', () => {
  const html = `<p><img src="media:${id}" alt="A cat"></p>`

  test('load from the URL supplied for their id', () => {
    const image = render(html, { [id]: 'https://blob.example.test/a?sig=1' })

    expect(image.querySelector('img')!.src).toBe(
      'https://blob.example.test/a?sig=1',
    )
  })

  test('match their id in any case', () => {
    const image = render(html.replace(id, id.toUpperCase()), {
      [id]: 'https://blob.example.test/a',
    })

    expect(image.querySelector('img')!.src).toBe('https://blob.example.test/a')
  })

  test('without a URL show their alt text', () => {
    const image = render(html).querySelector('img')!

    expect(image.hasAttribute('src')).toBe(false)
    expect(image.alt).toBe('A cat')
  })
})

describe('math', () => {
  test('inline math is drawn, with MathML for screen readers', () => {
    const card = render('<p><span class="math">\\(x^2\\)</span></p>')

    expect(card.querySelector('.katex-html')).not.toBeNull()
    expect(card.querySelector('math')).not.toBeNull()
    expect(card.querySelector('.katex-display')).toBeNull()
  })

  test('display math gets its own line', () => {
    const card = render('<div class="math">\n\\[\n\\int_0^1 x\\,dx\n\\]</div>')

    expect(card.querySelector('.katex-display math')).not.toBeNull()
  })

  test('text outside math stays as the author typed it', () => {
    const card = render('<p>\\(x\\) costs $5 or $$6$$</p>')

    expect(card.textContent).toBe('\\(x\\) costs $5 or $$6$$')
    expect(card.querySelector('.katex')).toBeNull()
  })

  test('invalid TeX is shown as its source', () => {
    const card = render('<p><span class="math">\\(\\frac{a\\)</span></p>')

    expect(card.textContent).toContain('\\frac{a')
  })

  test('TeX cannot add links', () => {
    const card = render(
      '<p><span class="math">\\(\\href{https://example.test}{x}\\)</span></p>',
    )

    expect(card.querySelector('a, [href]')).toBeNull()
  })

  test('a macro from one formula is unknown in the next card', () => {
    render('<p><span class="math">\\(\\gdef\\secret{leaked}\\)</span></p>')
    const card = render('<p><span class="math">\\(\\secret\\)</span></p>')

    expect(card.textContent).not.toContain('leaked')
  })
})

describe('code', () => {
  test('a known language is highlighted without changing the text', () => {
    const card = render(
      '<pre><code class="language-cs">if (a &lt; b) { return; }\n</code></pre>',
    )

    expect(card.querySelector('.hljs-keyword')!.textContent).toBe('if')
    expect(card.textContent).toBe('if (a < b) { return; }\n')
  })

  test.each([
    '<pre><code class="language-nonsense">if (x) return\n</code></pre>',
    '<pre><code>if (x) return\n</code></pre>',
    '<p><code>if (x) return</code></p>',
  ])('%s stays plain', (html) => {
    const card = render(html)

    expect(card.innerHTML).toBe(html)
  })
})
