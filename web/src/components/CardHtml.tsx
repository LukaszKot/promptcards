import { useLayoutEffect, useRef } from 'react'
import { renderCard, type CardMedia } from '../card-renderer/renderCard'

type Props = { html: string; media?: CardMedia }

export default function CardHtml({ html, media }: Props) {
  const ref = useRef<HTMLDivElement>(null)

  useLayoutEffect(() => renderCard(ref.current!, html, media), [html, media])

  return <div ref={ref} />
}
