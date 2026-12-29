// Which Scryfall token art a token is drawn with (src/duel/tokens.ts), run with `npm test`.
import assert from 'node:assert/strict'
import test from 'node:test'
import { choiceText } from '../src/duel/choices.ts'
import { tokenArtFor, tokenTextFor, type TokenIndex } from '../src/duel/tokens.ts'

const index: TokenIndex = {
  Spirit: [
    { colors: ['B'], power: '4', toughness: '4', art: 'art/tokens/black44.jpg' },
    { colors: ['W'], power: '1', toughness: '1', art: 'art/tokens/white11.jpg' },
    { colors: ['W'], power: '4', toughness: '4', art: 'art/tokens/white44.jpg' },
  ],
  Gremlin: [{ colors: ['R'], power: '2', toughness: '2', art: 'art/tokens/gremlin.jpg' }],
}

test('a token gets the art of its own kind: colors first, then power and toughness', () => {
  assert.equal(tokenArtFor(index, { name: 'Spirit', colors: ['White'], basePower: 1, baseToughness: 1 }), 'art/tokens/white11.jpg')
  assert.equal(tokenArtFor(index, { name: 'Spirit', colors: ['White'], basePower: 4, baseToughness: 4 }), 'art/tokens/white44.jpg')
  assert.equal(tokenArtFor(index, { name: 'Spirit', colors: ['Black'], basePower: 1, baseToughness: 1 }), 'art/tokens/black44.jpg')
})

test('a token with no exact match still gets its name\'s art; an unknown name gets none', () => {
  assert.equal(tokenArtFor(index, { name: 'Gremlin', colors: ['Red'], basePower: 3, baseToughness: 3 }), 'art/tokens/gremlin.jpg')
  assert.equal(tokenArtFor(index, { name: 'Construct', colors: [], basePower: 0, baseToughness: 0 }), null)
  assert.equal(tokenArtFor(index, { name: null }), null)
})

test('a token has the text printed on it, of several the one that fits what it can do', () => {
  const printed: TokenIndex = {
    Cragflame: [{ colors: [], art: 'c.jpg', texts: ['Equipped creature gets +1/+1 and has vigilance, trample, and haste.\nEquip {2}'] }],
    Spirit: [{ colors: ['W'], power: '1', toughness: '1', art: 's.jpg', texts: ["This token can't block.", 'Flying', ''] }],
  }
  assert.match(tokenTextFor(printed, { name: 'Cragflame', colors: [], tokenAbilities: 2 })!, /Equip \{2\}/)
  const spirit = { name: 'Spirit', colors: ['White'], basePower: 1, baseToughness: 1 }
  assert.equal(tokenTextFor(printed, { ...spirit, keywords: ['Flying'], tokenAbilities: 1 }), 'Flying')
  assert.equal(tokenTextFor(printed, { ...spirit, keywords: [], tokenAbilities: 1 }), "This token can't block.")
  assert.equal(tokenTextFor(printed, { ...spirit, tokenAbilities: 0 }), '')
  assert.equal(tokenTextFor(printed, { name: 'Nobody', tokenAbilities: 1 }), null)
})

test('colors to choose from show their mana symbols; other choices read as they are', () => {
  assert.equal(choiceText('Red', ['Red', 'Green']), '{R} Red')
  assert.equal(choiceText('{r}', ['{r}', '{g}']), '{r}')
  assert.equal(choiceText('Red', ['Red', 'Elf']), 'Red')
})
