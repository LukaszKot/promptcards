import hljs from 'highlight.js/lib/common'
import renderMathInElement from 'katex/contrib/auto-render'
import './card.css'

export type CardMedia = Readonly<Record<string, string>>

export function renderCard(
  element: HTMLElement,
  html: string,
  media: CardMedia = {},
) {
  const template = document.createElement('template')
  template.innerHTML = html

  resolveImages(template.content, media)
  renderMath(template.content)
  highlightCode(template.content)

  element.classList.add('card-content')
  element.replaceChildren(template.content)
}

function resolveImages(card: DocumentFragment, media: CardMedia) {
  for (const image of card.querySelectorAll('img')) {
    const id = image
      .getAttribute('src')
      ?.replace(/^media:/i, '')
      .toLowerCase()
    const url = id && media[id]
    if (url) {
      image.src = url
    } else {
      image.removeAttribute('src')
    }
  }
}

function renderMath(card: DocumentFragment) {
  for (const math of card.querySelectorAll<HTMLElement>('.math')) {
    renderMathInElement(math, {
      delimiters: [
        { left: '\\(', right: '\\)', display: false },
        { left: '\\[', right: '\\]', display: true },
      ],
      output: 'htmlAndMathml',
      throwOnError: false,
      maxSize: 50,
    })
  }
}

function highlightCode(card: DocumentFragment) {
  for (const code of card.querySelectorAll('pre > code')) {
    const language = /^language-(.+)$/.exec(code.className)?.[1]
    if (language && hljs.getLanguage(language)) {
      code.innerHTML = hljs.highlight(code.textContent ?? '', {
        language,
      }).value
    }
  }
}
