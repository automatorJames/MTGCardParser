import type { FlawKind } from '../../cards/copies/flaws.ts'

/** What the judge has to say of what is wrong with a card. */
const FOUND: Record<FlawKind, string> = {
  mirror: 'It faces the wrong way. I have met the original. It faced the other way, and wouldn\u2019t stop talking.',
  hue: 'These colors. I was there when the colors were decided. This wasn\u2019t one of them.',
  mustache: 'There is a mustache on it. I sat through the whole painting of this card. There was no mustache.',
  typo: 'That isn\u2019t how it is spelled. It is, in fact, not how anything is spelled.',
  font: 'I know every letter that was ever cast for these. I don\u2019t know these. They look cheerful.',
  tilt: 'It\u2019s crooked. Only a little. I\u2019ve come a long way on account of a little.',
}

export interface Step { does: 'call' | 'down' | 'lean' | 'take' | 'look' | 'read' | 'tear' | 'fine' | 'up'; who?: string; says?: string }
/** The whole of it, from the call to the way back up. */
export const steps = (foe: string, card: string, flaw: FlawKind, fine: number): Step[] => [
  { does: 'call', who: foe, says: 'Wait. Hold that one up. No, higher. \u2026 JUDGE!' },
  { does: 'down' },
  { does: 'lean', who: 'The Universal Judge', says: 'Good evening. Don\u2019t get up. I was only on the other side of the sky.' },
  { does: 'take', who: 'The Universal Judge', says: `${card}, you say. May I?` },
  { does: 'look', who: 'The Universal Judge', says: FOUND[flaw] },
  { does: 'read', who: 'The Universal Judge', says: 'I shall read you the rule. \u201cOne: cards should be cards.\u201d Yes, that\u2019s all of it. It has never needed a second page.' },
  { does: 'tear', who: 'The Universal Judge', says: 'I take no pleasure in this. A little. It\u2019s a good sound.' },
  { does: 'fine', who: 'The Universal Judge', says: `The duel is ${foe}\u2019s. ${fine ? `And ${fine} coin${fine === 1 ? '' : 's'} from you, for the stairs.` : 'There would be a fine, but I\u2019ve seen your purse. Let\u2019s not embarrass it.'} Everything else you own is still yours, and still real, I trust.` },
  { does: 'up' },
]
