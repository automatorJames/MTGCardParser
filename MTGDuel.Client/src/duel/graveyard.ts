// How many card types a graveyard holds, for delirium and its kin (kept free of imports, so `npm test` can load it).

const CARD_TYPES = ['Artifact', 'Battle', 'Creature', 'Enchantment', 'Instant', 'Kindred', 'Land', 'Planeswalker', 'Sorcery']

/** The card types among the cards, each once, in the alphabet's order: a supertype (legendary, basic) isn't one. */
export function cardTypes(cards: { types?: string[] }[]) {
  return CARD_TYPES.filter((type) => cards.some((c) => c.types?.includes(type)))
}

/** "7/4 types": the cards, and the card types among them. */
export function graveyardCount(cards: { types?: string[] }[]) {
  const types = cardTypes(cards).length
  return `${cards.length}/${types} ${types === 1 ? 'type' : 'types'}`
}
