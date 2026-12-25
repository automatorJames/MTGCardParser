import { GUARDIANS, type Guardian, holders, lordOf, postOf } from '../guardians/index.ts'
import type { Sim } from '../sim.ts'
import { fill } from '../factions/words.ts'

// What the guardians have to say of each other: of one who has fallen, and of one who still stands. Word gets round among them.
// {other} is whom it is about, and {place} what that one holds.

interface Mind { fallen: string[]; stands: string[]; /** Of one in particular, whether they stand or not. */ of?: Record<string, string> }

export const MINDS: Record<string, Mind> = {
  quibble: {
    fallen: ['I’ve had to cross {other} off the rota. It was a clean line, and I took no pleasure in it. Some.', 'I hear you went past {other} without the form. I’ve filled it in for you, under “theft, polite.”'],
    stands: ['{other} has never once sent in a report from {place}. I send reminders. I have a drawer of the reminders.'],
    of: { quorum: 'Madam Quorum signs my leave. All eight of her sign it, and no two on the same line.' },
  },
  percival: {
    fallen: ['We heard about {other}. Gregory went quite pale, and I had to sit in the sun until he came back.', 'You beat {other}? Gregory says that he’d have loomed harder.'],
    stands: ['{other} is nothing, over at {place}. No shadow to speak of. Gregory’s seen it.'],
    of: { gormagog: 'Gormagog and I write. He’s the only one who signs his name bigger than mine.', ossric: 'The king is terribly thin, and nobody dares to say so. Gregory nearly did.' },
  },
  brimble: {
    fallen: ['{other} fell? I sent a casserole. It fell as well.', 'So that was you, with {other}. I’d kept a table for the two of you, by the window.'],
    stands: ['{other}, at {place}, sent my soup back. By catapult.'],
    of: { ossric: 'King Ossric has my soup every Friday. I’ve seen where it goes, and I’ve said nothing.', simmer: 'The Duchess tried my kitchen once. She was the only one who found it cool.' },
  },
  nana: {
    fallen: ['You were kind to {other}, I hope, dear. They all bruise more than they say.', 'I’ve knitted something for {other}, since you were there. It’s for the pride. It goes round twice.'],
    stands: ['Do look in on {other}, at {place}, and see if there’s any eating done over there. I worry.'],
    of: { gormagog: 'Little Gormagog comes to tea. We’ve told him he’s enormous, dear, and you’re not to say otherwise.', oswin: 'Sir Oswin won’t have a scarf. He says he’s grown his own.', simmer: 'I’ve told Simmer: count to ten, and if that’s no good, count grandchildren.' },
  },
  oswin: {
    fallen: ['{other} is relieved, they say. How I envy the word.', 'The wren told me about {other}. She’d had it from a jay, so I took off a third.'],
    stands: ['{other} holds {place} still. A mere beginner. I doubt there’s so much as a daisy on them.'],
    of: { quercus: 'Quercus is my king, I think. I bowed to him in spring, and I’m nearly up again.', lintel: 'Lintel and I have held our ways the longest. One of us is oak, and the other only looks it.' },
  },
  lintel: {
    fallen: ['So {other} has given way. We say it isn’t the same as opening, but it is, a bit.', 'I heard that you got past {other}. Nobody slams for them, you know. I did it, once, softly.'],
    stands: ['{other} doesn’t even close properly, I’m told, over at {place}. It’s all bluster and no bolt.'],
    of: { oswin: 'Sir Oswin has moss, and people call it romantic. I’ve a little damp, and they call a man.' },
  },
  ottoline: {
    fallen: ['You beat {other}! Did anything come off? A button, a buckle? I’d pay for a buckle.', '{other}, defeated once. I’ve cut it out and put it in the album, next to a very nice moth.'],
    stands: ['I’ve asked {other}, at {place}, for a small keepsake. They won’t part with so much as a toenail.'],
    of: { quibble: 'Mr. Quibble let me have one of his stamps. It says “no.” I’m told that they all do.', rexTacet: 'There’s only the one key to Rex Tacet, and it’s in Rex Tacet. It keeps me up at night.' },
  },
  gormagog: {
    fallen: ['{other} FELL? I felt the ground shake! No, that was a cart! But I THOUGHT of them!', 'SO you beat {other}! I’d have done it myself! I had a STEP to get over first!'],
    stands: ['{other} trembles at my name, up at {place}! I had it sent there! In a LETTER!'],
    of: { rexTacet: 'Do NOT tell the big one in the Engine that I am WOUND! Daily! By a FRIEND! He would only be sad!', nana: 'That grandmother has a cup with my name on it! It’s a THIMBLE! It’s a very LARGE thimble!' },
  },
  reveille: {
    fallen: ['{other} was beaten, I hear, and before noon. That is what comes of lying in.', 'I had {other} down for reveille at five. You might have waited until after the parade.'],
    stands: ['{other} does not rise until eight, over at {place}. EIGHT. I have seen to it that the sun gets there early.'],
    of: { ossric: 'King Ossric complains of my crowing. He says that it wakes the dead. He would know.', simmer: 'The Grand Duchess glows all night. I have asked her to stop. It confuses the men.' },
  },
  quorum: {
    fallen: ['We have passed a motion of sympathy for {other}. Five to three. Arm Two laughed.', 'The matter of {other} is closed, we understand, and that you closed it. Arm Seven would like it in writing.'],
    stands: ['{other} sits alone at {place}, and calls that a decision. No second. No minutes. No arms to speak of.'],
    of: { quibble: 'Mr. Quibble writes to us daily. We answer him in eight different hands, so that it will last him.' },
  },
  ossric: {
    fallen: ['Poor {other}. One day in the best of health, and then you. It can happen to anyone living.', 'I sent a wreath to {other}. I had one by me. People will keep leaving them here.'],
    stands: ['{other} sends to ask how I am, from {place}. I say never better, and they write back at once, all surprised.'],
    of: { reveille: 'Is it that rooster who gets you up as well? I have not slept since I lay down.', brimble: 'Brimble’s soup is the only thing that I can keep down. I find it under the chair, afterwards.' },
  },
  simmer: {
    fallen: ['You beat {other}? I’m glad. I’m not jealous. That’s only the curtains.', 'I heard about {other}, and I took it very well. There used to be a second tower.'],
    stands: ['{other} wrote to me from {place} to say “relax.” I’ve still got the ashes of it.'],
    of: { nana: 'Nana Thunderhoof knitted me a tea cozy. I wear it on the big vent. It helps. DON’T tell her that it helps.', quercus: 'I waved to that acorn once. I only waved. They’ve moved him well back since.' },
  },
  quercus: {
    fallen: ['{other} has fallen? I shall fall too, one day. It will take an afternoon, and they will hear it at sea.', 'I had meant to crush {other} myself, in about three hundred years. You young people never wait.'],
    stands: ['{other} looks down on me, from {place}. Everyone does. I have made a list, and I have time.'],
    of: { oswin: 'Sir Oswin is my oldest knight. Things grow on him that will not grow on me. It is hardly fair.' },
  },
  rexTacet: {
    fallen: ['{other}. Stopped. I heard it. From here. It is very quiet. And then it is quieter.', 'You wound down {other}. I would have liked. To see. I do not turn round. It costs two.'],
    stands: ['{other} talks. At {place}. All day. So much spring. And nothing. To say.'],
    of: { gormagog: 'There is a small loud one. At a pass. Somebody winds him. Daily. I am. Glad.' },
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
