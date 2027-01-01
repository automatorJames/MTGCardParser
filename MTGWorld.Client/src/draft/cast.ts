// The townsfolk who draft, by their names (the server's, MTGWorld.Server/Draft/Drafters.cs, which knows how they pick and
// play): who they are and how they are dressed, as one of the people of a land by a number (world/crowd.ts), and what they say. Who
// each of them is was dealt by hand, so that they are a crowd like any other together with those who keep the stores and those who collect.

import { known } from '../world/crowd.ts'

export interface Drafter {
  region: number
  variant: number
  /** Said over a pack they like, and over one they don't; as they sit across from one for a match; and when that is over: won by them, or lost. */
  glad: string[]
  sad: string[]
  hello: string
  won: string
  lost: string
}

const WHO: Record<string, Drafter> = {
  'Marlow Quill': { region: 1, variant: known('black', 'm', 'young', 5009), glad: ['Noted.', 'That one gets underlined.'], sad: ['I have a word for this pack, but I\u2019ll write it instead.', 'Noted. Regrettably.'],
    hello: 'I\u2019ve written down how this ends. Shall we see?', won: 'As I had it. Page forty-one.', lost: 'I shall need a new page.' },
  'Old Tobbin': { region: 4, variant: known('white', 'm', 'old', 7002), glad: ['Now THAT is a creature.', 'It has legs like barrels. Lovely.'], sad: ['Too small. All of them. Too small.', 'I\u2019ve had bigger things in my soup.'],
    hello: 'I hope you\u2019ve brought something large.', won: 'You see? Size.', lost: 'Beaten by something that small. At my age.' },
  'Pip Underbell': { region: 3, variant: known('white', 'm', 'teen', 8002), glad: ['Mine! Done! Next!', 'Got it got it got it.'], sad: ['Boring. Boring. Next.', 'Can we go faster?'],
    hello: 'I\u2019ve already drawn my cards. Go!', won: 'Again? Again! Again?', lost: 'I wasn\u2019t ready! I was too ready!' },
  'Sister Aldith': { region: 0, variant: known('white', 'f', 'young', 6005), glad: ['Thank you, little one.', 'How kind of the pack.'], sad: ['Thank you all the same.', 'I\u2019m sure you did your best, cards.'],
    hello: 'May the shuffling be gentle to us both.', won: 'I thank your deck for its trouble.', lost: 'I\u2019m grateful. Give me a moment to be grateful.' },
  'Grisk the Tanner': { region: 2, variant: known('white', 'm', 'young', 1011), glad: ['Smells like Swamp. Good.', 'Heh.'], sad: ['No Swamp in it.', 'Who keeps opening flowers?'],
    hello: 'Swamp. You\u2019ll see.', won: 'Swamp.', lost: 'Not enough Swamp.' },
  'Wendell Oat': { region: 4, variant: known('white', 'm', 'young', 2007), glad: ['Oh, look at its FACE.', 'You\u2019re coming home with me.'], sad: ['I can\u2019t take you all. I\u2019m so sorry.', 'Somebody be nice to that Wall.'],
    hello: 'They\u2019re all very excited to meet you.', won: 'They did it together! I\u2019m so proud.', lost: 'It\u2019s alright, everyone. Back in the box. Soup later.' },
  'Dov Kettleby': { region: 3, variant: known('white', 'm', 'young', 10008), glad: ['Sniff. Aha. SNIFF.', 'I knew it. I could smell it from here.'], sad: ['Nothing. Not a whiff.', 'Someone\u2019s been at this one before me.'],
    hello: 'You smell of a decent rare. Let\u2019s find out which.', won: 'The nose knows.', lost: 'I had a cold.' },
  'Professor Lund': { region: 1, variant: known('white', 'm', 'middle', 5006), glad: ['This confirms everything!', 'Precisely as predicted, from now on.'], sad: ['An outlier. We ignore outliers.', 'My theory never mentioned this.'],
    hello: 'You are the control group. Don\u2019t be offended.', won: 'I\u2019ll publish by Thursday.', lost: 'Fascinating. The theory is unharmed. The Professor less so.' },
  'Hob Farthing': { region: 2, variant: known('white', 'm', 'young', 10006), glad: ['What\u2019d you take for\u2026 no, wait, it\u2019s mine.', 'That\u2019s a night\u2019s lodging, that is.'], sad: ['I couldn\u2019t give this one away.', 'I\u2019ll swap you this whole pack for a button.'],
    hello: 'Before we begin: what would you take for your chair?', won: 'Pleasure doing business.', lost: 'Double or nothing? On credit?' },
  'Isidor Marsh': { region: 2, variant: known('asian', 'm', 'young', 6004), glad: ['Hmm-hmm-hmmm.', 'Oh, you shouldn\u2019t have let that go.'], sad: ['Hm.', 'That was the better half?'],
    hello: 'I remember everything I passed you. It wasn\u2019t much.', won: 'Hmm-hmm. Hmmm.', lost: 'I seem to have passed you too good a half.' },
  'Bram Cooper': { region: 0, variant: known('white', 'm', 'middle', 4003), glad: ['Another squire! That makes nine.', 'In you go, lad, plenty of room.'], sad: ['One big one. What would I do with ONE?', 'Not a squire in sight.'],
    hello: 'There are a lot of us. I thought I should say.', won: 'Everyone did a little. That\u2019s the trick of it.', lost: 'All of them? You got ALL of them?' },
  'Yago Finch': { region: 1, variant: known('hispanic', 'm', 'teen', 8004), glad: ['My cousin has one of these.', 'My cousin will never believe this.'], sad: ['My cousin warned me about packs like this.', 'My cousin would have opened a better one.'],
    hello: 'My cousin says hello. And good luck. My cousin thinks you\u2019ll need it.', won: 'Wait till I tell my cousin!', lost: 'We won\u2019t mention this to my cousin.' },
  'Ulf Two-Hats': { region: 4, variant: known('white', 'm', 'young', 13002), glad: ['Picking hat stays on.', 'A two-hat card, that one.'], sad: ['Regretting hat. Where\u2019s my regretting hat?', 'I took the wrong one. I always take the wrong one.'],
    hello: 'One moment. Which hat is for playing?', won: 'I\u2019ll need a third hat for this.', lost: 'Regretting hat it is.' },
  'Cole Maddock': { region: 3, variant: known('white', 'm', 'teen', 8009), glad: ['That burns. Good.', 'Hot.'], sad: ['Doesn\u2019t burn.', 'Wet. This whole pack is wet.'],
    hello: 'Twenty life is twenty matches. I counted.', won: 'Mind the ash.', lost: 'I\u2019ve gone out.' },
  'Uncle Percival': { region: 0, variant: known('white', 'm', 'middle', 5004), glad: ['Clean, upright, and well pressed. Good.', 'A respectable card at last.'], sad: ['I am not touching that. Where are my gloves?', 'What WOULD its mother say.'],
    hello: 'Sit up straight. Now shuffle properly.', won: 'And let that be a lesson. You may have a mint.', lost: 'Hmph. You may have a mint anyway.' },
  'Jory Larkspur': { region: 4, variant: known('asian', 'm', 'teen', 8012), glad: ['Six forests! No, seven!', 'That\u2019s one more for the green pile.'], sad: ['No forests. Not one. I counted twice.', 'Zero. Zero is also a number.'],
    hello: 'You have seventeen lands. I can tell by the way you sit.', won: 'And that makes twenty! I kept count.', lost: 'I counted wrong. I have NEVER counted wrong.' },
  'Tomas Wick': { region: 2, variant: known('hispanic', 'm', 'young', 12003), glad: ['Oh, that\u2019ll be over quickly.', 'Short and sharp.'], sad: ['This pack is about turn nine. I don\u2019t do turn nine.', 'So slow. So very slow.'],
    hello: 'I have something in the oven. Let\u2019s be brief.', won: 'And the pie isn\u2019t even brown yet.', lost: 'Well. Now I smell burning.' },
  'The Miller': { region: 3, variant: known('white', 'm', 'middle', 8), glad: ['Mm.', 'Grist.'], sad: ['Chaff.', 'Mm. No.'],
    hello: 'The last one asked what happened to my deck too.', won: 'Ground fine.', lost: 'The stones will hear of this.' },
  'Ned Copperpot': { region: 1, variant: known('white', 'm', 'teen', 8003), glad: ['Pretty! PRETTY!', 'Ooh, look at the picture.'], sad: ['Not one with a dragon on it.', 'So brown.'],
    hello: 'If I win, can I just hold your nicest one for a while?', won: 'Did you see how pretty it was when it hit you?', lost: 'It was still the prettier deck.' },
  'Brother Fenwick': { region: 0, variant: known('white', 'm', 'young', 6004), glad: ['I really shouldn\u2019t. But I shall.', 'The vow says nothing about THIS one.'], sad: ['Poverty indeed.', 'I\u2019ll take the worst one. No, truly. It\u2019s the vow.'],
    hello: 'I own none of these cards. Spiritually.', won: 'I\u2019ll give the win away. To myself, for now.', lost: 'To lose is to have less. Splendid. Splendid.' },
  Rook: { region: 2, variant: known('white', 'm', 'young', 9001), glad: ['\u2026', '\u2026heh.'], sad: ['\u2026', '\u2026no.'],
    hello: '\u2026you\u2019re in my chair. No. Stay.', won: '\u2026', lost: '\u2026good.' },
  'August Thorne': { region: 4, variant: known('black', 'm', 'young', 12005), glad: ['I had one of these when I won. Last year.', 'A winner\u2019s pick. I\u2019d know.'], sad: ['The packs were better last year. When I won.', 'I won with worse. I won, you know.'],
    hello: 'You\u2019ll want to remember this. I won last year.', won: 'That\u2019s two years, then.', lost: 'I still won last year.' },
}

/** What anybody says who isn't known for anything. */
const PLAIN: [hello: string, won: string, lost: string][] = [
  ['I finished early for this. Good luck.', 'Well! Wait till they hear at home.', 'Good game. I had two lands in hand the whole time.'],
  ['I\u2019ve played this deck since spring. Cut?', 'It finally came together.', 'It did that in spring, too.'],
  ['Nice sleeves. High roll starts?', 'You had me worried there.', 'I should have kept the other hand.'],
  ['I only came for the biscuits. Somehow I\u2019m playing.', 'Oh! Is that it? Did I win?', 'Back to the biscuits, then.'],
  ['My sideboard is mostly notes to myself. Ready?', 'Note to self: do that again.', 'Note to self.'],
  ['We\u2019re neighbors, nearly. No mercy, though.', 'No hard feelings. The whole street saw it.', 'You\u2019ll be the talk of the street.'],
]
/** People of a town who play in its tournament: the page knows them, and says so before they are shown. */
const LOCALS = new Map<string, Drafter>()
export function introduce(people: readonly { name: string; region: number; variant: number }[]) {
  people.filter(x => !WHO[x.name]).forEach(({ name, region, variant }, i) => {
    const [hello, won, lost] = PLAIN[i % PLAIN.length]
    LOCALS.set(name, { region, variant, glad: [], sad: [], hello, won, lost })
  })
}

export const drafter = (name: string): Drafter => WHO[name] ?? LOCALS.get(name) ?? WHO['Old Tobbin']
export const drafters = Object.keys(WHO)
