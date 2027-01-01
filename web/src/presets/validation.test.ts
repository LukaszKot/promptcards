import { describe, expect, it } from 'vitest'
import { defaultPreset } from '../test/fakeApi'
import { changesOf, toForm, validate, type PresetForm } from './validation'

const form = toForm(defaultPreset)
const numbers = Array(21).fill('0.5')

function isValid(field: keyof PresetForm, value: string) {
  return !(field in validate({ ...form, [field]: value }))
}

it('accepts the defaults', () => {
  expect(validate(form)).toEqual({})
})

describe('accepted values', () => {
  it.each<[keyof PresetForm, string]>([
    ['name', 'x'.repeat(200)],
    ['newPerDay', '0'],
    ['reviewsPerDay', '9999'],
    ['learningSteps', '30s  1m 2h 1d'],
    ['learningSteps', '36500d'],
    ['relearningSteps', ''],
    ['desiredRetention', '0.7'],
    ['desiredRetention', '0.97'],
    ['maximumInterval', '1'],
    ['maximumInterval', '36500'],
    ['leechThreshold', '0'],
    ['fsrsParameters', numbers.join(', ')],
    ['fsrsParameters', numbers.join('\n')],
  ])('%s: %s', (field, value) => {
    expect(isValid(field, value)).toBe(true)
  })
})

describe('refused values', () => {
  it.each<[keyof PresetForm, string]>([
    ['name', ' '],
    ['name', 'x'.repeat(201)],
    ['newPerDay', ''],
    ['newPerDay', '-1'],
    ['newPerDay', '1.5'],
    ['newPerDay', '2147483648'],
    ['reviewsPerDay', 'many'],
    ['learningSteps', ''],
    ['learningSteps', '0m'],
    ['learningSteps', '10'],
    ['learningSteps', '1.5m'],
    ['learningSteps', '36501d'],
    ['relearningSteps', '0s'],
    ['relearningSteps', '1w'],
    ['desiredRetention', ''],
    ['desiredRetention', '0.69'],
    ['desiredRetention', '0.98'],
    ['maximumInterval', '0'],
    ['maximumInterval', '36501'],
    ['leechThreshold', '-1'],
    ['fsrsParameters', numbers.slice(1).join(' ')],
    ['fsrsParameters', [...numbers.slice(1), 'x'].join(' ')],
  ])('%s: %s', (field, value) => {
    expect(isValid(field, value)).toBe(false)
  })
})

describe('changes', () => {
  it('are empty when nothing changed', () => {
    expect(changesOf(defaultPreset, form)).toEqual({})
  })

  it('have only what changed, with numbers as numbers', () => {
    expect(
      changesOf(defaultPreset, {
        ...form,
        name: 'Exam',
        newPerDay: '5',
        desiredRetention: '0.85',
        buryNew: false,
        fsrsParameters: numbers.join(' '),
      }),
    ).toEqual({
      name: 'Exam',
      options: {
        newPerDay: 5,
        desiredRetention: 0.85,
        buryNew: false,
        fsrsParameters: Array(21).fill(0.5),
      },
    })
  })
})
