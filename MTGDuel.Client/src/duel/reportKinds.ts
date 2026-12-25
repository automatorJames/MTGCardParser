/** The three kinds of report (the server accepts only these); each goes to different work. */
export const REPORT_KINDS = [
  {
    key: 'engine', label: 'Engine bug', keyHint: '1',
    hint: 'The rules went wrong: a card did the wrong thing, something legal was refused, something illegal was allowed.',
    placeholder: 'What the game did, and what the rules say should have happened',
  },
  {
    key: 'bot', label: 'Bot play', keyHint: '2',
    hint: "A decision to improve: e.g. it cast an instant in its main phase for no reason, attacked into a sure loss, wasted a removal spell.",
    placeholder: 'What the bot did, and what it should have done instead',
  },
  {
    key: 'interface', label: 'Duel interface', keyHint: '3',
    hint: "The screen: it showed or asked something wrongly, was confusing, or can't do something it should.",
    placeholder: 'What the screen did, and what you expected instead',
  },
] as const

/** In a larger game there is more to go wrong than its duels: what is offered there besides. */
export const WORLD_KIND = {
  key: 'world', label: 'The world', keyHint: '4',
  hint: 'Anything outside the duel: a place, a creature, somebody\u2019s words, cards or coins that aren\u2019t right.',
  placeholder: 'What you saw or did, and what you expected instead',
} as const

export type ReportKind = (typeof REPORT_KINDS)[number]['key'] | (typeof WORLD_KIND)['key']
export type Kind = (typeof REPORT_KINDS)[number] | typeof WORLD_KIND

export const reportKindLabel = (key: string) => [...REPORT_KINDS, WORLD_KIND].find((k) => k.key === key)?.label ?? key
