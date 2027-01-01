export type CardMedia = Readonly<Record<string, string>>

export function renderCard(
  element: HTMLElement,
  html: string,
  _media: CardMedia = {},
) {
  element.innerHTML = html
}
