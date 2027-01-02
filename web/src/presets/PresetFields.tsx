import Accordion from '@mui/material/Accordion'
import AccordionDetails from '@mui/material/AccordionDetails'
import AccordionSummary from '@mui/material/AccordionSummary'
import ExpandMoreRoundedIcon from '@mui/icons-material/ExpandMoreRounded'
import FormControlLabel from '@mui/material/FormControlLabel'
import MenuItem from '@mui/material/MenuItem'
import Stack from '@mui/material/Stack'
import Switch from '@mui/material/Switch'
import TextField, { type TextFieldProps } from '@mui/material/TextField'
import Typography from '@mui/material/Typography'
import type { ReactNode } from 'react'
import type { PresetErrors, PresetForm } from './validation'

type KeysOf<T> = {
  [Key in keyof PresetForm]: PresetForm[Key] extends T ? Key : never
}[keyof PresetForm]

type Props = {
  form: PresetForm
  errors: PresetErrors
  disabled: boolean
  onChange: (change: Partial<PresetForm>) => void
}

const mixes = {
  mixed: 'Mix with reviews',
  before: 'Before reviews',
  after: 'After reviews',
}

const leechActions = {
  tagAndSuspend: 'Tag and suspend',
  tagOnly: 'Tag only',
}

export default function PresetFields({
  form,
  errors,
  disabled,
  onChange,
}: Props) {
  function text(
    key: KeysOf<string>,
    label: string,
    { helperText, ...props }: TextFieldProps = {},
  ) {
    return (
      <TextField
        label={label}
        fullWidth
        disabled={disabled}
        value={form[key]}
        error={key in errors}
        helperText={errors[key] ?? helperText}
        onChange={(event) => onChange({ [key]: event.target.value })}
        {...props}
      />
    )
  }

  function number(key: KeysOf<string>, label: string, helperText?: string) {
    return text(key, label, {
      helperText,
      slotProps: { htmlInput: { inputMode: 'decimal' } },
    })
  }

  function choice(
    key: KeysOf<string>,
    label: string,
    options: Record<string, string>,
  ) {
    return text(key, label, {
      select: true,
      children: Object.entries(options).map(([value, name]) => (
        <MenuItem key={value} value={value}>
          {name}
        </MenuItem>
      )),
    })
  }

  function toggle(key: KeysOf<boolean>, label: string) {
    return (
      <FormControlLabel
        label={label}
        disabled={disabled}
        control={
          <Switch
            checked={form[key]}
            onChange={(_, checked) => onChange({ [key]: checked })}
          />
        }
      />
    )
  }

  return (
    <Stack spacing={4}>
      {text('name', 'Name')}
      <Group title="Daily limits">
        {number('newPerDay', 'New prompts per day')}
        {number('reviewsPerDay', 'Maximum reviews per day')}
        {toggle('newIgnoresReviewLimit', 'New prompts ignore the review limit')}
      </Group>
      <Group title="Learning">
        {text('learningSteps', 'Learning steps', {
          helperText: 'Such as 1m 10m 1d',
        })}
        {text('relearningSteps', 'Relearning steps', {
          helperText: 'Can be empty',
        })}
      </Group>
      <Group title="Reviews">
        {number('desiredRetention', 'Desired retention', 'From 0.70 to 0.97')}
        {number('maximumInterval', 'Maximum interval (days)')}
      </Group>
      <Group title="Leeches">
        {number('leechThreshold', 'Leech threshold (lapses)', '0 turns it off')}
        {choice('leechAction', 'Leech action', leechActions)}
      </Group>
      <Group title="Burying siblings until the next day">
        {toggle('buryNew', 'Bury new siblings')}
        {toggle('buryReviews', 'Bury review siblings')}
        {toggle('buryInterdayLearning', 'Bury interday learning siblings')}
      </Group>
      <Group title="Order">
        {choice('newMix', 'New prompts', mixes)}
        {choice('interdayLearningMix', 'Interday learning', mixes)}
        <Typography variant="body2" sx={{ color: 'text.secondary' }}>
          New prompts come in the order their cards were created. Reviews come
          by due date, then at random.
        </Typography>
      </Group>
      <Accordion variant="outlined" disableGutters>
        <AccordionSummary expandIcon={<ExpandMoreRoundedIcon />}>
          Advanced
        </AccordionSummary>
        <AccordionDetails>
          {text('fsrsParameters', 'FSRS parameters', {
            multiline: true,
            helperText: '21 numbers, separated by spaces',
          })}
        </AccordionDetails>
      </Accordion>
    </Stack>
  )
}

function Group({ title, children }: { title: string; children: ReactNode }) {
  return (
    <Stack spacing={2}>
      <Typography component="h2" sx={{ fontWeight: 600 }}>
        {title}
      </Typography>
      {children}
    </Stack>
  )
}
