import { EditorState } from '@codemirror/state'
import { expect, test } from 'vitest'
import { wrapInCloze } from './cloze'

function wrap(text: string, from: number, to: number, reuse = false) {
  const state = EditorState.create({
    doc: text,
    selection: { anchor: from, head: to },
  })
  const { state: after } = state.update(wrapInCloze(state, reuse))
  return { text: after.doc.toString(), cursor: after.selection.main }
}

test.each([
  ['Paris', false, '{{c1::Paris}}'],
  ['Paris', true, '{{c1::Paris}}'],
  ['Paris {{c1::a}}', false, '{{c2::Paris}} {{c1::a}}'],
  ['Paris {{c1::a}} {{c3::b}}', true, '{{c3::Paris}} {{c1::a}} {{c3::b}}'],
  ['Paris {{c1,12::a}}', false, '{{c13::Paris}} {{c1,12::a}}'],
])('wrapping the first word of "%s" (reuse: %s)', (text, reuse, expected) => {
  expect(wrap(text, 0, 5, reuse).text).toBe(expected)
})

test('the cursor goes after a wrapped selection', () => {
  const { text, cursor } = wrap('In Paris', 3, 8)

  expect(cursor.empty).toBe(true)
  expect(cursor.head).toBe(text.length)
})

test('without a selection the cursor goes inside the deletion', () => {
  const { text, cursor } = wrap('In ', 3, 3)

  expect(text).toBe('In {{c1::}}')
  expect(text.slice(cursor.head)).toBe('}}')
})
