import assert from 'node:assert/strict'
import { test } from 'node:test'
import { elsewhere, letter } from '../src/ui/menu/users.ts'

test('what is sent with a password says where the game is, who one is there and how to get in', () => {
  const x = { id: 3, name: 'Ann', password: 'abcd-efgh-jkmn' }
  assert.equal(letter(x, ' https://game.example.com '), 'Overworld: https://game.example.com\nName: Ann\nPassword: abcd-efgh-jkmn')
  assert.match(letter(x, ''), /^Overworld: \(the game’s address\)\n/)
  assert.equal(elsewhere(new URL('http://localhost:5395/')), null)
  assert.equal(elsewhere(new URL('http://127.0.0.1:5395/')), null)
  assert.equal(elsewhere(new URL('https://game.example.com/?seed=3')), 'https://game.example.com')
})
