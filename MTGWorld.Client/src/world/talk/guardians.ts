import { GUARDIANS, type Guardian, holders, lordOf, postOf } from '../guardians/index.ts'
import type { Sim } from '../sim.ts'
import { fill } from '../factions/words.ts'

// What the guardians have to say of each other: of one who has fallen, and of one who still stands. Word gets round among them.
// {other} is whom it is about, and {place} what that one holds.

interface Mind { fallen: string[]; stands: string[]; /** Of one in particular, whether they stand or not. */ of?: Record<string, string> }

export const MINDS: Record<string, Mind> = {
  quibble: {
    fallen: ['I hear that you beat {other}. I’ve taken {other} off the duty list, and it took me three forms.', 'So you got past {other}. You’ll need a form for that as well, but I’ve filled it in for you.'],
    stands: ['{other}, who guards {place}, never sends me a report. I’ve written forty reminders.'],
    of: { quorum: 'Madam Quorum has to sign my leave. She has eight arms, and every one of them signs differently.' },
  },
  percival: {
    fallen: ['I heard that you beat {other}. My shadow, Gregory, was very upset about it.', 'You beat {other}? My shadow Gregory says that he’d have been harder to beat.'],
    stands: ['{other} guards {place}, but has a very ordinary shadow. Not at all like my Gregory.'],
    of: { gormagog: 'I write letters to Gormagog. He’s the only guardian who signs his name bigger than I do.', ossric: 'King Ossric is very thin these days. He’s been dead for years, and nobody dares to tell him.' },
  },
  brimble: {
    fallen: ['You beat {other}? I sent some soup over, to cheer {other} up.', 'So you’re the one who beat {other}. We were all surprised, us guardians.'],
    stands: ['I sent {other} a pot of my soup, at {place}. It came straight back.'],
    of: { ossric: 'King Ossric eats my soup every Friday. He’s a skeleton, so it goes right through him, but I don’t mention it.', simmer: 'Grand Duchess Simmer came to dinner once. She’s so hot-tempered that my candles melted.' },
  },
  nana: {
    fallen: ['You beat {other}, dear? I hope that you were kind about it.', 'I’m knitting a scarf for {other}, dear, since you won that duel. Losing makes one feel the cold.'],
    stands: ['If you go and duel {other}, at {place}, do say hello from Nana. I worry whether {other} eats enough.'],
    of: { gormagog: 'Little Gormagog comes to tea with me. He thinks he’s a giant, dear, so please don’t tell him he isn’t.', oswin: 'I offered Sir Oswin a scarf. He said no, because he has moss.', simmer: 'I’ve told Simmer to count to ten when she’s angry. She got to four, last time.' },
  },
  oswin: {
    fallen: ['I heard from a wren that you beat {other}. I’ve stood guard so long that I’m a little jealous.', 'So {other} has lost to you, and may go home at last. I’ve moss on me, I’ve been standing here so long.'],
    stands: ['{other} still guards {place}. A beginner, next to me: I’ve stood here so long that I have daisies.'],
    of: { quercus: 'Quercus is my king. He’s an acorn now, but he means to be an oak.', lintel: 'Lintel and I have been guardians for the longest. Lintel is a real door, and I only feel like one.' },
  },
  lintel: {
    fallen: ['So you got past {other}. I’m a door, so I know how it feels when somebody gets through.', 'I heard that you beat {other}. I slammed once, very softly, in sympathy.'],
    stands: ['{other} guards {place}, but isn’t even a door. I don’t know how that’s supposed to work.'],
    of: { oswin: 'Sir Oswin has moss on him, and everybody says how romantic. I’ve a little damp, and they send for a carpenter.' },
  },
  ottoline: {
    fallen: ['You beat {other}! Did you bring me something of theirs? I collect things from guardians.', 'So {other} has lost a duel. I’ve cut the story out of the paper, and put it in my collection.'],
    stands: ['I asked {other}, at {place}, for something for my collection. {other} said no.'],
    of: { quibble: 'Mr. Quibble gave me one of his rubber stamps for my collection. It says “no.”', rexTacet: 'I’d love to have the key that winds up Rex Tacet. But it’s stuck in his back.' },
  },
  gormagog: {
    fallen: ['You beat {other}? HA! I could have done that too! I just haven’t had TIME!', 'SO you beat {other}! But you haven’t beaten ME! I am much BIGGER!'],
    stands: ['{other} guards {place}, and is AFRAID of me! I know, because I wrote a letter to say so!'],
    of: { rexTacet: 'Rex Tacet is a big machine, and I am a SMALL one! I mean a BIG one! Don’t tell him that I need winding up!', nana: 'Nana Thunderhoof invites me to tea! My cup is ENORMOUS! She says it’s a thimble!' },
  },
  reveille: {
    fallen: ['I hear that you beat {other}. That is what happens to a guardian who sleeps late.', 'So {other} lost to you. You may have noticed that I get up at five. I do not lose.'],
    stands: ['{other}, at {place}, does not get up before eight. No wonder nobody is afraid.'],
    of: { ossric: 'King Ossric complains that my crowing wakes the dead. He is dead himself, so he should know.', simmer: 'Grand Duchess Simmer glows so brightly at night that my soldiers can’t sleep. I have written to her.' },
  },
  quorum: {
    fallen: ['We have heard that you beat {other}. My arms took a vote, and five of the eight were sorry.', 'You beat {other}, we are told. Three of my arms applauded, and I have spoken to them.'],
    stands: ['{other} guards {place} with only one opinion. I have eight arms, and we vote on everything.'],
    of: { quibble: 'Mr. Quibble writes to us every day. Each of my eight arms answers him, so he has plenty to file.' },
  },
  ossric: {
    fallen: ['You beat {other}? What a pity. I have never felt better myself, whatever people say.', 'I sent flowers to {other} after that duel. People keep leaving flowers here, and I can’t think why.'],
    stands: ['{other} wrote from {place} to ask whether I’m dead. What a question! I’m only pale.'],
    of: { reveille: 'Marshal Reveille crows at five every morning. It would wake the dead, and I should know, as it woke me.', brimble: 'Brimble brings me soup on Fridays. It’s very good, though I always seem to spill it.' },
  },
  simmer: {
    fallen: ['You beat {other}? I’m not angry. I’m not angry at ALL. Do ignore the smoke.', 'I heard that you beat {other}, and I stayed very calm. Only one of the curtains caught fire.'],
    stands: ['{other} wrote to me from {place} and told me to relax. I burned the letter. By accident.'],
    of: { nana: 'Nana Thunderhoof tells me to count to ten when I’m angry. It does help. Don’t tell her that it helps.', quercus: 'I waved at Quercus once, and singed a leaf. He has kept well away from me since.' },
  },
  quercus: {
    fallen: ['You have beaten {other}? I had planned to do that myself, in about three hundred years.', 'So {other} has fallen. I am only an acorn now, but one day I shall be an oak, and nobody will beat me.'],
    stands: ['{other}, at {place}, laughs because I am only an acorn. I am patient. I will grow.'],
    of: { oswin: 'Sir Oswin is my most loyal knight. He has stood in one place so long that he’s growing moss.' },
  },
  rexTacet: {
    fallen: ['{other} has lost. I heard. I am a machine. I do not say much.', 'You beat {other}. That was. Well played. Now I must. Save my spring.'],
    stands: ['{other}, at {place}, talks a great deal. I do not. It winds me down.'],
    of: { gormagog: 'Gormagog is a machine. Like me. But small. And very loud.' },
  },
}

/** What a guardian says of another just now: of the last who fell, if they haven't said so yet, and else of somebody they think of. n counts how often they have been asked. */
export function wordOn(sim: Sim, g: Guardian, n: number): string | null {
  const mind = MINDS[g.key], gates = [...holders(sim.world)], hold = (o: Guardian) => (o.home === 'pass' ? gates.find(([, h]) => h === o)?.[0] : sim.world.sites.find(s => s.kind === 'keep' && lordOf(s.region) === o))
  const down = [...sim.beaten].flatMap(post => GUARDIANS.filter(o => o !== g && postOf(o) === post)).reverse(), up = GUARDIANS.filter(o => o !== g && !down.includes(o) && hold(o))
  if (!mind) return null
  const say = (o: Guardian, lines: string[]) => fill(lines[(n + o.key.length) % lines.length], { other: o.name, place: hold(o)?.name.replace(/^The /, 'the ') ?? 'their post' })
  const all = [...down.slice(0, 1).map(o => say(o, mind.fallen)), ...Object.values(mind.of ?? {}), ...down.slice(1, 2).map(o => say(o, mind.fallen)), ...(up.length ? [say(up[(n + g.key.length + sim.day) % up.length], mind.stands)] : [])]
  return all[n % all.length] ?? null
}
