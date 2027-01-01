import './card.css'
import { renderCard } from './renderCard'

window.PromptCards = {
  render: (html, media) =>
    renderCard(document.getElementById('card')!, html, media),
}
