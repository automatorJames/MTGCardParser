import { Black, Blue, Colorless, Green, Red, White } from '../area.ts'

// What is said of who holds what, at dawn and in the towns. In braces: {place} is a territory, {by} the side that did it, {from} the
// one it was done to, {town} a town, {foe} whoever threatens it, {days} and {n} numbers in words.

export const SIDES: Record<number, string> = { [White]: 'White', [Blue]: 'Blue', [Black]: 'Black', [Red]: 'Red', [Green]: 'Green', [Colorless]: 'the Engine' }

/** A patch taken, by who took it. */
export const TAKEN: Record<number, readonly string[]> = {
  [White]: ['{place} belongs to White this morning. The grass has already been told to stand up straight.', 'White has taken {place} from {from}, and has begun ironing it.', '{place} woke up White. There were trumpets. They were very sorry about the hour.'],
  [Blue]: ['Blue has {place}. Nobody saw it happen, and Blue says you did.', '{place} went to Blue in the night. It was all in a letter {from} hadn’t opened.', 'Blue holds {place} now, and it’s a little damp.'],
  [Black]: ['{place} has gone to Black. {from} signed something.', 'Black moved into {place} overnight and has turned all the pictures to the wall.', '{place} is Black’s. The crows knew yesterday.'],
  [Red]: ['Red has taken {place}! By morning most of it was out.', '{place} fell to Red before breakfast. Breakfast fell to Red as well.', 'Red charged at {place} in the dark, and to its own surprise it was there.'],
  [Green]: ['{place} is Green now. It just grew over the fence.', 'Green has {place}. {from} was asked to leave by a tree.', 'Overnight {place} came up Green, and rather a lot of it.'],
  [Colorless]: ['The Engine has {place}. It filled in a form first.', '{place} has been switched on. It belongs to the Engine.', '{place} hums this morning. {from} says it didn’t use to.'],
}
/** The same, if the player's hunting had emptied it, or had brought down its lord. */
export const EMPTIED = ['With hardly anyone left in {place}, {by} simply walked in. They’re a rougher lot.', '{by} found {place} empty and the door open. That was your doing.']
export const TOPPLED = ['With its lord beaten, {place} has gone to {by}. {from} blames you, and so does the lord.', '{by} has {place}. A castle without a lord is only a very cold house.']
export const MUSTER = ['{by} is gathering near {place}. Beat {n} of theirs and they may think better of it.', 'Campfires round {place}, and all of them {by}’s. They’d turn back if {n} of them were beaten.', '{by} wants {place}, and has started looking at it in a certain way. {n} of theirs beaten would put them off.']
export const FOILED = ['{by} has gone home. They say they never wanted {place}.', 'The march on {place} is off. {by} says it was a picnic.', '{by} won’t be coming to {place}. You saw to that, and they’ve written your name down.']
export const WARY = ['They’re keeping out of your way in {place}. Another few and there’ll be nobody left.', 'Word has got round {place} about you. Curtains twitch in the hedges.']
export const QUIET = ['It’s gone very quiet in {place}. You’ve hunted it out.', 'There’s nobody left to meet in {place}. Somebody will notice that it’s empty.']
export const GUESTS = ['{by}’s creatures have moved into {place}, where it was so quiet. They’re stronger than what you were used to.', '{place} isn’t empty any more. {by} sent the big ones.']
export const BACK = ['The visitors have left {place}, and its own have come back and are counting the spoons.', '{place} has its own creatures about again.']
export const SHAKEN = ['The lord of {place} is beaten. By dawn it’ll be somebody else’s.', '{place} has no lord tonight, and the neighbors have heard.']

/** For a dawn on which there is nothing to tell. */
export const NOTHING = ['Nothing changed hands in the night but a sock.', 'All borders are where they were left.', 'A calm night. Even Red slept, and it says so itself.', 'No news. The crier read out a recipe.', 'The maps are still right, for once.', 'Nobody marched on anybody. It rained in one place and not in another.', 'It was a night like any other, only later.', 'All’s well. A goose disagrees.']

export const THREAT = ['{town} sends word: the {foe} is at the gate and won’t leave. {days}, they say, and no more.', 'A runner from {town}, out of breath: the {foe} has moved in by the gate. They can hold out for {days}.', '{town} would like it known that the {foe} is no friend of theirs. It gives them {days}.']
export const HURRY = ['{town} still has the {foe} at the gate. {days} left.', 'From {town}: “It’s still here. {days} left. No hurry. Some hurry.”']
export const LOST = ['Nobody came to {town}. They’ve taken your picture down, and your life on the road is one less.', '{town} paid the {foe} to go away. They don’t speak of you as they did. That’s one life less on the road.']
export const LEFT = ['The {foe} got bored and left {town}. They’d hoped somebody would come.', '{town} has got rid of the {foe} by itself, by pretending to be out.']
export const SAVED = ['{town} won’t forget it: one more life for you on the road, for as long as they’re safe.', 'They’ve named a bun after you in {town}. You have one more life on the road while they’re safe.']
export const HELPED = ['{town} counts you as a friend now. That’s one more life on the road, for as long as they’re safe.']
export const HELD = ['{town} is safe again, thanks to you. The link holds.', 'You came! {town} knew you would. Mostly. The link holds.']

/** What makes one who threatens a town unlike others of its kind: it goes before the kind's name, as in "the Uninvited Juggernaut". */
export const NUISANCES = ['Uninvited', 'Self-Appointed', 'Door-to-Door', 'Unreasonable', 'Loitering', 'Toll-Taking', 'Overdue', 'Slightly Famous', 'Unpaid', 'Tone-Deaf', 'Twice-Banned', 'Very Local']

/** Puts words in the blanks, and a capital at the beginning of it and of each sentence. */
export const fill = (text: string, blanks: Record<string, string | number>): string =>
  text.replace(/\{(\w+)\}/g, (_, k: string) => String(blanks[k] ?? `{${k}}`)).replace(/(^|[.!?] )(“?)([a-z])/g, (_, a: string, q: string, c: string) => a + q + c.toUpperCase())
/** A name as it stands in the middle of a sentence. */
export const midway = (name: string): string => name.replace(/^The /, 'the ')
