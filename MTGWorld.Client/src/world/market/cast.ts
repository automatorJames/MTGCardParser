import type { Look } from '../sim/types.ts'

// Who is to be met at the night market: those who keep the stalls, and those who are only looking. What they look like is in
// art/looks/market.ts, by `look`.

export type StallKey = 'pawn' | 'doubt' | 'fence' | 'odd' | 'soup'

export interface Seller {
  key: StallKey
  look: Look
  name: string
  /** What hangs over the stall. */
  sign: string
  prompt: string
  /** The stripes of the awning. */
  cloth: readonly [string, string]
  /** What they say as one steps up, whichever it is; when something is bought; and when there is nothing left, or nothing to be done. */
  hello: string[]
  sold: string[]
  bare: string[]
}

export const SELLERS: Record<StallKey, Seller> = {
  // A badger. She has a glass for looking at things and another for looking at whoever brings them.
  pawn: {
    key: 'pawn', look: 'threepence', name: 'Aunt Threepence', sign: 'Lost & Not Asked After', prompt: 'See what Aunt Threepence has', cloth: ['#8a3f5c', '#e8c98a'],
    hello: ['I sell cards that robbers have stolen, dear. If one of them is yours, you can buy it back.', 'Everything here fell out of somebody’s pocket last night. Have a look for yours.', 'A snail brought me half of these cards. He is the slowest thief I know, and the most reliable.', 'The robbers bring me what they steal. They’re lovely boys, really. One of them is three raccoons.'],
    sold: ['There you are, dear. Do hold on to it this time.', 'Put it in your deck, dear. Robbers never take a card out of a deck.', 'Sold! I shall tell the snail. He’ll be so pleased.'],
    bare: ['I’ve nothing to sell tonight, dear. The robbers had bad luck. That’s good luck for you.', 'That’s all of it sold, dear. Come back another night.'],
  },
  // A fox who has the word Honest on his cart, his scarf and his birth certificate, each in a different hand.
  doubt: {
    key: 'doubt', look: 'abel', name: 'Honest Abel', sign: 'Honest Abel', prompt: 'Look over Honest Abel’s cards', cloth: ['#c9682f', '#f3e6c4'],
    hello: ['Very cheap cards, these. I won’t swear that they’re all real. Look closely.', 'About half of my cards are real. That\u2019s more than anybody else here will admit.', 'Look as closely as you like. I’d hold the lamp, but my arm gets tired just then.', 'My father was honest, and his father was honest, and between them they lost the farm.'],
    sold: ['Real as you or me! Realer than me.', 'You’ve an eye, haven’t you? I’d hoped you hadn’t.'],
    bare: ['Cleaned out! I’ll have to go home and draw some more. Drawer. Get some more out of the drawer.'],
  },
  // A coat, a hat, and between them nothing but a pair of eyes.
  fence: {
    key: 'fence', look: 'nobody', name: 'Nobody in Particular', sign: 'No Such Stall', prompt: 'Show Nobody what you have', cloth: ['#3a3f5e', '#5f6a92'],
    hello: ['Got a fake you want to be rid of? I\u2019ll give you a coin or two for it, and I never saw you.', 'I buy the cards no shop will take. Bent, burnt, chewed, or fakes. Got any?', 'No names. I’ve only the one, and I’m not using it.', 'What do I want them for? Wallpaper. Say it was wallpaper.'],
    sold: ['This never happened. Mind the step.', 'Lovely. Horrible. Lovely.', 'You’ve never seen me before. You’re doing very well at it.'],
    bare: ['You’ve no fakes and no ruined cards. Good cards I don’t buy. Take those to a shop.'],
  },
  // A moth, who only came for the lamp, and has been in business ever since.
  odd: {
    key: 'odd', look: 'lumen', name: 'Madame Lumen', sign: 'Found by Moonlight', prompt: 'See Madame Lumen’s things', cloth: ['#5a4a8c', '#cfc2ee'],
    hello: ['I only came for the lamp. That was eleven years ago.', 'I sell playmats, dice and card backs that no shop has. Only at night. I like the lamps.', 'Touch anything you like. I do. It’s mostly how I see.', 'I did sell wool scarves too. I don’t know what happened to them. I may have eaten them.'],
    sold: ['It suits you. Hold it a little nearer the light. Nearer. Oh, that’s nice.', 'Gone to a good home! Is it a bright one?'],
    bare: ['All gone. There’s the lamp, but the lamp isn’t for sale. The LAMP is not for SALE.'],
  },
  // A skeleton in an apron. He has it on good authority that the soup is good.
  soup: {
    key: 'soup', look: 'ladle', name: 'Old Ladle', sign: 'Soup', prompt: 'Have a bowl of soup, 3 coins', cloth: ['#4f8a5a', '#f0ead0'],
    hello: ['Eat up. You’re nothing but skin.', 'I can’t taste it myself. It goes straight through me.', 'It’s mostly leek. The rest of it has asked not to be named.', 'There’s bone in it. That’s a family recipe.', 'It warms you right down to the bone. I should know.', 'No, no, sit. I’ve been on my feet for two hundred years. You get used to it.'],
    sold: ['On the house. The house is a cart, so mind the wheel.'],
    bare: ['You’re full, and you still came back. I’d cry, if I’d kept the parts.'],
  },
}

export interface Guest { look: Look; name: string; region: number; prompt: string; lines: string[]; size?: number }
/** Those who are only looking. A few of them come each time. */
export const GUESTS: Guest[] = [
  { look: 'scarecrow', name: 'A Scarecrow, Off Duty', region: 4, prompt: 'Nod to the scarecrow', lines: ['You haven’t seen me. The crows think I’m still out there.', 'I’m only stretching my leg.', 'I wanted to buy a hat. I’ve had this one off me by a goat.'] },
  { look: 'wizard', name: 'An Illusion of a Wizard', region: 1, prompt: 'Speak to the wizard', lines: ['I’m not here, I’m in bed. Don’t poke it. It took all evening.', 'The soup went through me and I still paid for it.', 'If I wake up, somebody else will have to finish my sentence and'] },
  { look: 'golem', name: 'The Line', region: 8, prompt: 'Ask what the line is for', size: 1.15, lines: ['I AM IN THE LINE. THERE IS NO LINE. I AM THE LINE.', 'I WAS TOLD TO WAIT HERE. THAT WAS BEFORE THE FOREST.', 'YOU MAY GO FIRST. I HAVE GROWN FOND OF IT.'] },
  { look: 'skeleton', name: 'A Late Uncle', region: 2, prompt: 'Speak to the uncle', lines: ['Late? I’m early. It’s hardly gone midnight.', 'The cook’s my nephew. You can see it round the jaw.', 'I came for my watch. I pawned it when there were still pockets.'] },
  { look: 'merfolk', name: 'Somebody from the River', region: 1, prompt: 'Speak to the merfolk', lines: ['Is it always this dry up here? How do you all stand it?', 'I’m told soup is a very small river. I’ll take four.', 'I sold my shadow to Nobody. He gave me a fair price. I do miss it at noon.'] },
  { look: 'drifter', name: 'A Sleepwalker', region: 6, prompt: 'Speak softly', lines: ['Zzz. Half a pound of dice, please. Zzz. No, unsalted.', 'Zzz. I had this same dream, and you had better shoes in it.', 'Zzz. Don’t wake me. I’ve nearly got enough for the horse.'] },
  { look: 'goblin', name: 'A Goblin with a List', region: 3, prompt: 'Read over the goblin’s shoulder', size: 0.8, lines: ['Item one: fire. Item two: more. That’s the list.', 'They won’t sell me the lamp. They won’t sell me ANY of the lamps.', 'I’m not robbing anybody tonight! It’s my night off. I’m robbing on Thursday.'] },
  { look: 'elf', name: 'An Elf Who Is Just Looking', region: 4, prompt: 'Speak to the elf', lines: ['I’m just looking. I’ve been just looking since the spring before last.', 'We don’t need lanterns. We’ve wonderful eyesight. Is that a lantern? Can I hold it?', 'I heard there’d be soup, over three hills. That’s how good these are.'] },
]

/** What is told of it on the morning before. {way} is which way from {town} it will be. */
export const RUMORS = [
  'They say there’ll be lanterns {way} of {town} tonight. They say to bring coins, and not to say who says.', 'Somebody bought up every lamp wick in {town} this morning. Look {way} of it after dark.', 'Chalked on a gate in {town}: LATE MARKET, TONIGHT, {way}. FOLLOW YOUR NOSE.',
  'A cart full of awnings went out of {town} at dawn, going {way}, driven by a skeleton. He waved.', 'The crows of {town} have been talking about soup all morning. Tonight, they say, {way} of town.', 'There’s a badger asleep on a crate {way} of {town}. The crate says NOT BEFORE DARK.',
]
/** As it comes into sight. */
export const SIGHTED = ['Lanterns, where there was only grass this morning.', 'Lamplight, and a smell of soup. Nobody here is robbing anybody.']
/** As it goes, for whoever is still there. */
export const PACKED = 'The lamps go out one after another. There’s a field here, and a smell of leek.'
/** By the light of the next day. */
export const AFTER = ['A ring of flattened grass, a candle stub, and one very small boot.', 'Nothing here but a field. It smells a little of soup.', 'Wheel marks come in from four sides. None of them go out again.']
