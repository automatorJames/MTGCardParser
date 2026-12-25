import { Black, Blue, Colorless, Green, Red, White } from '../area.ts'

// What is said of who holds what, at dawn and in the towns. In braces: {place} is a territory, {by} the side that did it, {from} the
// one it was done to, {town} a town, {foe} whoever threatens it, {days} and {n} numbers in words.

export const SIDES: Record<number, string> = { [White]: 'White', [Blue]: 'Blue', [Black]: 'Black', [Red]: 'Red', [Green]: 'Green', [Colorless]: 'the Engine' }

/** A patch taken, by who took it. */
export const TAKEN: Record<number, readonly string[]> = {
  [White]: ['White has taken {place} from {from}. There are new creatures there, and very tidy grass.', '{place} belongs to White this morning, and White’s flag is up.'],
  [Blue]: ['Blue has taken {place} from {from}. Blue’s creatures live there now, and it’s a little damp.', '{place} went to Blue in the night. Nobody saw it happen until morning.'],
  [Black]: ['Black has taken {place} from {from}. You’ll meet Black’s creatures there now.', '{place} went over to Black in the night. The crows have moved in already.'],
  [Red]: ['Red has taken {place} from {from}! It was quick, and rather loud.', 'Red charged into {place} in the dark, and holds it this morning.'],
  [Green]: ['Green has taken {place} from {from}. There are trees where there weren’t any yesterday.', '{place} is Green’s this morning, and so are the creatures in it.'],
  [Colorless]: ['The Engine has taken {place} from {from}. Its machines walk about there now.', '{place} belongs to the Engine this morning. You can hear it humming.'],
}
/** The same, if the player's hunting had emptied it, or had brought down its lord. */
export const EMPTIED = ['You beat so many creatures in {place} that {by} could walk in and take it. Stronger ones live there now.', '{by} found {place} nearly empty after your duels there, and took it from {from}.']
export const TOPPLED = ['You beat the lord of the castle in {place}, and so {by} has taken it from {from}.', 'With its lord beaten, {place} couldn’t be defended. {by} holds it now.']
export const MUSTER = ['{by} is about to attack {place}. Beat {n} of {by}’s creatures there, and the attack is off.', '{by}’s creatures are gathering round {place}. If you beat {n} of them, the rest will go home.', '{by} wants to take {place}. You can stop it by beating {n} of {by}’s creatures there.']
export const FOILED = ['{by} has given up on {place}, because you beat too many of its creatures.', 'The attack on {place} is off, thanks to you. {by} has gone home.', '{place} is safe from {by}. That was your doing.']
export const WARY = ['There aren’t many creatures left in {place}. A few more duels, and it will be empty.', 'You’ve beaten most of the creatures in {place}, and the rest are keeping out of your way.']
export const QUIET = ['You’ve beaten every creature in {place}. Before long, others will move in.', 'There’s nobody left to duel in {place}. Others will come in a day or two.']
export const GUESTS = ['{by}’s creatures have moved into {place}, now that it’s empty. They’re stronger than the ones you beat.', '{place} isn’t empty anymore. {by} has sent strong creatures there.']
export const BACK = ['The strong visitors have left {place}, and its own creatures are back.', '{place} has its own creatures again.']
export const SHAKEN = ['You’ve beaten the lord of {place}. By morning another color will have taken it.', '{place} has no lord tonight, and its neighbors know. One of them will have it by dawn.']

/** For a dawn on which there is nothing to tell. */
export const NOTHING = ['Nobody attacked anybody last night.', 'All the borders are where they were yesterday.', 'It was a quiet night, and even Red slept through it.', 'There’s no news this morning, so enjoy your breakfast.', 'The map is still right this morning.', 'No land has changed hands. It did rain a little.', 'It was a calm night on every border.', 'All’s well in every land this morning.']

export const THREAT = ['{town} needs your help: the {foe} is at the gate and won’t leave. You have {days} to beat it.', 'A runner has come from {town}. The {foe} is blocking the gate, and they can hold out for {days}.', 'The {foe} is standing at the gate of {town}. If nobody beats it within {days}, they’ll have to pay it to leave.']
export const HURRY = ['The {foe} is still at the gate of {town}. You have {days} left to beat it.', '{town} is still waiting for somebody to beat the {foe}, with {days} left.']
export const LOST = ['Nobody came to help {town}, and it isn’t your friend anymore. You have one life less on the road.', '{town} had to pay the {foe} to go away. You’ve lost a friend there, and one life on the road.']
export const LEFT = ['The {foe} has left {town} by itself. People there had hoped that somebody would come.', '{town} is rid of the {foe}. It got tired of waiting, and went home.']
export const SAVED = ['You saved {town}, and it’s your friend now. You have one more life in duels on the road.', '{town} is safe, thanks to you. As its friend you have one more life in duels on the road.']
export const HELPED = ['{town} is your friend now. You have one more life in duels on the road, for as long as it’s safe.']
export const HELD = ['{town} is safe again, thanks to you, and it’s still your friend.', 'You came and beat it! {town} is safe, and still your friend.']

/** What makes one who threatens a town unlike others of its kind: it goes before the kind's name, as in "the Uninvited Juggernaut". */
export const NUISANCES = ['Uninvited', 'Self-Appointed', 'Door-to-Door', 'Unreasonable', 'Loitering', 'Toll-Taking', 'Overdue', 'Slightly Famous', 'Unpaid', 'Tone-Deaf', 'Twice-Banned', 'Very Local']

/** Puts words in the blanks, and a capital at the beginning of it and of each sentence. */
export const fill = (text: string, blanks: Record<string, string | number>): string =>
  text.replace(/\{(\w+)\}/g, (_, k: string) => String(blanks[k] ?? `{${k}}`)).replace(/(^|[.!?] )(“?)([a-z])/g, (_, a: string, q: string, c: string) => a + q + c.toUpperCase())
/** A name as it stands in the middle of a sentence. */
export const midway = (name: string): string => name.replace(/^The /, 'the ')
