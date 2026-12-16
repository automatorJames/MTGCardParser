import assert from 'node:assert/strict'
import test from 'node:test'
import { logParts } from '../src/duel/logText.ts'

const kinds = (text: string, cards: string[] = [], opponents: string[] = ['Search']) =>
  logParts(text, cards, opponents).filter((p) => p.kind).map((p) => `${p.kind}:${p.text}`)

test('a log line sets apart its players, cards, zones and amounts', () => {
  assert.deepEqual(kinds('Search cast Scorching Dragonfire targeting Lionheart Glimmer', ['Scorching Dragonfire', 'Lionheart Glimmer']),
    ['opponent:Search', 'card:Scorching Dragonfire', 'card:Lionheart Glimmer'])
  assert.deepEqual(kinds('Unsettling Twins dealt 3 damage to You', ['Unsettling Twins']), ['card:Unsettling Twins', 'amount:3 damage', 'you:You'])
  assert.deepEqual(kinds('You lost 2 life (6)'), ['you:You', 'amount:2 life', 'amount:(6)'])
  assert.deepEqual(kinds('Mountain entered the battlefield', ['Mountain']), ['card:Mountain', 'zone:the battlefield'])
})

test('a card named like a zone word is the card, and words inside others are left alone', () => {
  assert.deepEqual(kinds('Search cast Hand That Feeds', ['Hand That Feeds']), ['opponent:Search', 'card:Hand That Feeds'])
  assert.deepEqual(kinds('Youthful Knight entered the battlefield', ['Youthful Knight']), ['card:Youthful Knight', 'zone:the battlefield'])
})

test('the parts put back together are the line', () => {
  const text = 'Grizzly Bears was returned to its owner\'s hand'
  assert.equal(logParts(text, ['Grizzly Bears'], []).map((p) => p.text).join(''), text)
})
