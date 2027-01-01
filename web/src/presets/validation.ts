import type { Preset, PresetChanges } from './api'

type Options = Preset['options']

export type PresetForm = {
  name: string
  newPerDay: string
  reviewsPerDay: string
  newIgnoresReviewLimit: boolean
  learningSteps: string
  relearningSteps: string
  desiredRetention: string
  maximumInterval: string
  leechThreshold: string
  leechAction: string
  buryNew: boolean
  buryReviews: boolean
  buryInterdayLearning: boolean
  newMix: string
  interdayLearningMix: string
  fsrsParameters: string
}

export type PresetErrors = Partial<Record<keyof PresetForm, string>>

const maxNameLength = 200
const maxDays = 36_500
const maxInteger = 2_147_483_647
const parameterCount = 21
const secondsPerUnit: Record<string, number> = {
  s: 1,
  m: 60,
  h: 3_600,
  d: 86_400,
}

export function toForm({ name, options }: Preset): PresetForm {
  return {
    ...options,
    name,
    newPerDay: String(options.newPerDay),
    reviewsPerDay: String(options.reviewsPerDay),
    desiredRetention: String(options.desiredRetention),
    maximumInterval: String(options.maximumInterval),
    leechThreshold: String(options.leechThreshold),
    fsrsParameters: options.fsrsParameters.join(' '),
  }
}

export function validate(form: PresetForm): PresetErrors {
  const errors: Record<string, string | undefined> = {
    name: checkName(form.name),
    newPerDay: checkWholeNumber(form.newPerDay, 0, maxInteger),
    reviewsPerDay: checkWholeNumber(form.reviewsPerDay, 0, maxInteger),
    learningSteps: form.learningSteps.trim()
      ? checkSteps(form.learningSteps)
      : 'Enter at least one step.',
    relearningSteps: checkSteps(form.relearningSteps),
    desiredRetention: isBetween(form.desiredRetention, 0.7, 0.97)
      ? undefined
      : 'Enter a number from 0.70 to 0.97.',
    maximumInterval: checkWholeNumber(form.maximumInterval, 1, maxDays),
    leechThreshold: checkWholeNumber(form.leechThreshold, 0, maxInteger),
    fsrsParameters: checkParameters(form.fsrsParameters),
  }
  return Object.fromEntries(
    Object.entries(errors).filter(([, message]) => message),
  )
}

export function changesOf(preset: Preset, form: PresetForm): PresetChanges {
  const saved = toForm(preset)
  const { name, ...values } = form
  const sent: Options = {
    ...values,
    newPerDay: Number(form.newPerDay),
    reviewsPerDay: Number(form.reviewsPerDay),
    desiredRetention: Number(form.desiredRetention),
    maximumInterval: Number(form.maximumInterval),
    leechThreshold: Number(form.leechThreshold),
    fsrsParameters: splitWords(form.fsrsParameters).map(Number),
  }
  const options = Object.fromEntries(
    Object.entries(sent).filter(
      ([key]) =>
        form[key as keyof PresetForm] !== saved[key as keyof PresetForm],
    ),
  )
  return {
    ...(name !== saved.name && { name }),
    ...(Object.keys(options).length > 0 && { options }),
  }
}

function checkName(name: string) {
  if (!name.trim()) {
    return 'Enter a name.'
  }
  return name.length > maxNameLength
    ? `Use at most ${maxNameLength} characters.`
    : undefined
}

function checkWholeNumber(text: string, min: number, max: number) {
  if (/^\d+$/.test(text.trim()) && isBetween(text, min, max)) {
    return undefined
  }
  return max === maxInteger
    ? 'Enter a whole number, 0 or more.'
    : `Enter a whole number from ${min} to ${max.toLocaleString('en')}.`
}

function checkSteps(text: string) {
  const steps = text.split(/\s+/).filter(Boolean).map(secondsOf)
  if (steps.some((seconds) => seconds === null)) {
    return 'Use whole numbers with a unit (s, m, h or d), separated by spaces, such as 1m 10m 1d.'
  }
  return steps.every(
    (seconds) => seconds! > 0 && seconds! <= maxDays * secondsPerUnit.d,
  )
    ? undefined
    : 'Each step must be longer than 0 and at most 36,500 days.'
}

function secondsOf(step: string) {
  const match = /^(\d+)([smhd])$/.exec(step)
  return match && Number(match[1]) <= maxInteger
    ? Number(match[1]) * secondsPerUnit[match[2]]
    : null
}

function checkParameters(text: string) {
  const values = splitWords(text).map(Number)
  return values.length === parameterCount && values.every(Number.isFinite)
    ? undefined
    : `Enter exactly ${parameterCount} numbers, separated by spaces.`
}

function isBetween(text: string, min: number, max: number) {
  return text.trim() !== '' && Number(text) >= min && Number(text) <= max
}

function splitWords(text: string) {
  return text.split(/[\s,]+/).filter(Boolean)
}
