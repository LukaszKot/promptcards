import { expect, test } from 'vitest'
import { changesOf, emptyForm, fieldsOf, missingFields } from './cardForm'

const form = {
  ...emptyForm('deck'),
  front: 'Q',
  back: 'A',
  text: '{{c1::T}}',
  extra: ' ',
  addReverse: true,
}

test('only the fields of the chosen type are sent', () => {
  expect(fieldsOf({ ...form, type: 'basic' })).toEqual({
    front: 'Q',
    back: 'A',
    addReverse: false,
  })
  expect(fieldsOf({ ...form, type: 'basicOptionalReverse' })).toEqual({
    front: 'Q',
    back: 'A',
    addReverse: true,
  })
  expect(fieldsOf({ ...form, type: 'cloze', extra: 'E' })).toEqual({
    text: '{{c1::T}}',
    extra: 'E',
    addReverse: false,
  })
})

test('required fields that are blank are missing', () => {
  expect(missingFields({ ...form, back: ' \n' })).toEqual(['Back'])
  expect(missingFields({ ...form, type: 'cloze', text: '' })).toEqual(['Text'])
})

test('an update has only what changed', () => {
  expect(changesOf(form, form)).toEqual({})
  expect(changesOf(form, { ...form, deckId: 'other' })).toEqual({
    deckId: 'other',
  })
  expect(changesOf(form, { ...form, tags: ['net'] })).toEqual({
    tags: ['net'],
  })
  expect(changesOf(form, { ...form, back: 'B' })).toEqual({
    fields: { front: 'Q', back: 'B', addReverse: false },
  })
  expect(changesOf(form, { ...form, type: 'cloze' })).toEqual({
    type: 'cloze',
    fields: { text: '{{c1::T}}', addReverse: false },
  })
})

test('text that the type does not use is not a change', () => {
  expect(changesOf(form, { ...form, text: 'other' })).toEqual({})
})
