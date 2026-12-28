import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'

type Props = { title: string; children?: ReactNode }

export default function Page({ title, children }: Props) {
  return (
    <>
      <Typography variant="h1" sx={{ mb: 3 }}>
        {title}
      </Typography>
      {children}
    </>
  )
}
