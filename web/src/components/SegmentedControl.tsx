import Box from '@mui/material/Box'

type Option<T extends string> = { value: T; label: string }

type Props<T extends string> = {
  name: string
  labelledBy: string
  options: Option<T>[]
  value: T
  onChange: (value: T) => void
}

export default function SegmentedControl<T extends string>({
  name,
  labelledBy,
  options,
  value,
  onChange,
}: Props<T>) {
  return (
    <Box
      role="radiogroup"
      aria-labelledby={labelledBy}
      sx={{
        display: 'inline-flex',
        p: '3px',
        gap: '2px',
        borderRadius: 2.5,
        bgcolor: 'divider',
      }}
    >
      {options.map((option) => {
        const selected = option.value === value
        return (
          <Box
            component="label"
            key={option.value}
            sx={{
              position: 'relative',
              px: 2,
              py: 0.75,
              borderRadius: 2,
              fontSize: '0.875rem',
              fontWeight: selected ? 600 : 500,
              color: selected ? 'text.primary' : 'text.secondary',
              bgcolor: selected ? 'background.paper' : 'transparent',
              boxShadow: selected ? '0 1px 2px rgb(0 0 0 / 0.12)' : 'none',
              cursor: 'pointer',
              transition: 'background-color 150ms, color 150ms',
              '@media (prefers-reduced-motion: reduce)': { transition: 'none' },
              '&:has(input:focus-visible)': {
                outline: 2,
                outlineColor: 'primary.main',
                outlineOffset: 2,
              },
            }}
          >
            <Box
              component="input"
              type="radio"
              name={name}
              value={option.value}
              checked={selected}
              onChange={() => onChange(option.value)}
              sx={{
                position: 'absolute',
                inset: 0,
                m: 0,
                opacity: 0,
                cursor: 'pointer',
              }}
            />
            {option.label}
          </Box>
        )
      })}
    </Box>
  )
}
