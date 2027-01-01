import type { CardMedia } from './renderCard.ts'

declare global {
  interface Window {
    PromptCards: { render: (html: string, media?: CardMedia) => void }
  }
}
