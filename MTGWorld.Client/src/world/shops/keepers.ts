// Who keeps the stores, two sorts to a land, and what they have to say. Every store of a sort in a land is kept by one family, which has first names enough to go round.

export interface Keeper {
  /** The last name, or what comes after the first; and the first names, one to a town. */
  family: string
  first: string[]
  /** How they look (art/looks/keepers.ts). */
  look: string
  /** {same} and {cross} are whoever keeps a store of the same sort and of the other in the nearest other town of the land, {sameTown} and {crossTown}, and {hand} whoever helps out here. */
  lines: string[]
}

const W: Keeper[] = [
  { family: 'Pennant of the Guild', first: ['Dame Clarity', 'Dame Honor', 'Dame Prudence', 'Dame Constance', 'Dame Verity'], look: 'guildmistress', lines: [
    'Welcome, duelist. Boots off the benches, elbows off the opponent.', 'We buy by the four here. One of a card is a keepsake. Four of a card is a plan.',
    'The bracket is final. The bracket has always been final. Please stop moving your name.', 'Shuffle, present, shake hands. In that order. We had a year of the other order.',
    'My sister {same} keeps the hall in {sameTown}. Her tables are longer. We don\u2019t discuss it.', 'Every banner here was won. Except that one. That one is a tablecloth.',
    'Silence is not required during play. It is only admired.', 'A fair price, a fair match, and a fairly good soup at noon.',
    'I have refereed four hundred matches and been thanked twice. Both times by the loser.', 'You\u2019ll find sets of four at the price of three. It is not generosity. It is tidiness.',
    'If you\u2019re early you\u2019re on time. If you\u2019re on time you have a round loss.', 'Somebody once drew here. Not a card. The match. We rang the bell for it.'] },
  { family: 'Goldhelm, Steward', first: ['Sir Aldous', 'Sir Bertrand', 'Sir Corwin', 'Sir Dunstan', 'Sir Everard'], look: 'steward', lines: [
    'Halt! Who goes th\u2014 oh, a customer. Sorry. Habit.', 'I retired from the wall to a quieter life. Then I saw a prerelease.',
    'That cup is solid gold. Do lift it. No? Nobody ever has. Wise.', 'We play within the ropes so that nobody is tempted to help.',
    'Four of a kind, neatly squared, and I\u2019ll give you more than anyone. I do like them squared.', 'The helmet stays on. There was an incident with a bent corner.',
    'I once held a bridge alone for three days. Tournaments are longer.', 'Judge! Ha. No, nobody\u2019s in trouble. I just like saying it.',
    '{cross} runs the guild hall in {crossTown}. Rows and rows of tables. No sense of theater.', 'Keep your deck on the table and your sword under it.',
    'I polish the trophies at dawn. Also at noon. It\u2019s mostly polishing, this job.', 'The champion\u2019s chair is not for sitting. It is for aspiring at.'] },
]
const U: Keeper[] = [
  { family: 'Brackwater', first: ['Marina', 'Coral', 'Ondine', 'Shelly', 'Pearl'], look: 'tidekeeper', lines: [
    'Mind the gap. The gap is most of the shop.', 'High tide at four. Prices stay where they are; the floor doesn\u2019t.',
    'Everything\u2019s sleeved. Everything has to be sleeved. I lost a whole Tuesday to damp.', 'The boats come in with the cards. I don\u2019t ask from where. They\u2019re boats.',
    'Do you smell fish? Good. If you ever don\u2019t, tell me.', 'Three lots on the block today. {hand} has the hammer, and has waited all week for the hammer.',
    'We flooded once in my grandmother\u2019s day and she said, \u201cWell, that\u2019s that, then.\u201d And opened on Wednesday.', 'If a duck looks at you, bid. It means the duck is out.',
    'Hold your cards up as you cross. Higher. There you go.', 'I\u2019d offer you a dry seat, but I\u2019d be lying.',
    'Islands are free. Look around you.', 'Some shops have regulars. We have regulars and a tide table.'] },
  { family: 'Oarwright, Gondolier', first: ['Teague', 'Marlow', 'Finnian', 'Wade', 'Pell'], look: 'gondolier', lines: [
    'Counter\u2019s in the boat. Boat\u2019s in the shop. Shop\u2019s in the sea. It\u2019s all quite orderly.', 'Lean over and point. Don\u2019t lean over and fall.',
    'I sing for free. I stop singing for two coins.', 'The big fish in the tank is called Counterspell. He just looks at you until you go away.',
    'I had a dry shop once. Nobody remembered it.', 'If it floats, it\u2019s stock. If it sinks, it\u2019s a rare with a story.',
    'Bidding\u2019s over there on the planks. Raise your hand slowly. Quick hands have bought some terrible things.', 'My aunt {cross} has a proper pier, in {crossTown}. Show-off.',
    'Rock the boat and the foils slide to the left. That\u2019s how you know they\u2019re foils.', 'Draw two cards, discard a boot. That\u2019s fishing.',
    'You drip less than my last customer. He was an octopus. Lovely manners, eight sleeves.', 'I\u2019ll row you to the good ones. There. We\u2019re here.'] },
]
const B: Keeper[] = [
  { family: 'Moulder', first: ['Mr. Ossian', 'Mr. Septimus', 'Mr. Ambrose', 'Mr. Crispin', 'Mr. Lucius'], look: 'pawnbroker', lines: [
    'I didn\u2019t see you come in. I won\u2019t have seen you leave.', 'That card has only been buried once.',
    'A crease is where the character gets in.', 'Is it real? Everything is real, friend. Real what, is the question.',
    'No returns. No receipts. No reflections, either. Don\u2019t mention the mirror.', 'I give a fair price. Ask anyone. Not him. Not her. Ask the raven.',
    'It fell off a cart. A slow cart. Into a deep pocket.', 'We\u2019re open all night. We\u2019re not really open in the day. We just don\u2019t shut.',
    'The coffin\u2019s not for sale. It\u2019s occupied. By merchandise. Mostly.', 'You could hold it up to the light. If we had a light.',
    'Everybody pays, sooner or later. I also do installments.', 'My sister-in-law {cross} has the other cellar, in {crossTown}. She\u2019s the honest one. She says.'] },
  { family: 'Moulder, Widow', first: ['Mrs. Drusilla', 'Mrs. Hester', 'Mrs. Agatha', 'Mrs. Lavinia', 'Mrs. Prunella'], look: 'widow', lines: [
    'Come in, dear, you\u2019re letting the dark out.', 'My late husband collected. So did my other late husband. Between them they had a full set.',
    'Every card on those shelves was somebody\u2019s favorite. Somebody who owed me.', 'Tea? It\u2019s only tea. They always ask.',
    'This one\u2019s a little foxed. So am I. We\u2019re still playable.', 'I never ask where a card has been. I ask whether it was followed.',
    'If the clock strikes thirteen, that\u2019s just the clock. Pay it no mind and no interest.', 'I shan\u2019t swear it\u2019s genuine. I shan\u2019t swear at all, in front of the raven. He repeats things.',
    'A third of the price, dear, for two thirds of the card.', 'You have a kind face. I\u2019ve had three of those on the shelf since spring.',
    'Do shut the lid when you\u2019ve finished looking.', 'My brother-in-law {cross}, in {crossTown}, would charge you more, and he\u2019d cough.'] },
]
const R: Keeper[] = [
  { family: 'Cinderbraid', first: ['Magda', 'Dagna', 'Brenna', 'Ruska', 'Kessa'], look: 'smith', lines: [
    'Table\u2019s hot! Everything\u2019s hot! Hello!', 'You want a pack? Beat the anvil for it. Coins are for people with no wrists.',
    'My dice were cast from a dragon\u2019s tooth. Or a cow\u2019s. The man was vague.', 'We lose one deck a week to sparks. It\u2019s always somebody\u2019s control deck. Funny, that.',
    'Haggling\u2019s fine. Louder, though. I can\u2019t hear you over the bellows.', 'Play fast! That table\u2019s only wood!',
    '{cross} in {crossTown} has lava right through the middle of the shop. It\u2019s said to help people make up their minds.', 'If you smell burning, that\u2019s Tuesday.',
    'I don\u2019t do sleeves myself. A card should be a bit singed. Shows it\u2019s lived.', 'Double or nothing? I\u2019m joking. I\u2019m not joking.',
    'Three damage to the face. That\u2019s how we say good morning.', 'Nobody\u2019s ever slept in my shop. Come in, sit down, attack somebody.'] },
  { family: 'Slagfoot', first: ['Grob', 'Snikket', 'Fizz', 'Rukk', 'Blim'], look: 'goblinsmith', lines: [
    'Welcome welcome! Do not touch orange floor! Orange floor is not floor!', 'Boss is at lunch. I am boss. I am having lunch.',
    'You roll, I roll, somebody shouts. Is best kind of shopping.', 'We had door mat. Door mat fell in. We had other door mat.',
    'This card is very strong. I know, because I was hit with it.', 'Prices are what I say. I say them very fast so you must listen.',
    'Bridge is safe! Bridge is nearly safe! Bridge is there!', 'I count your money now. One. Two. Many. Good!',
    'I built this shop with my own hands. And some of cousin\u2019s hands.', 'Is not on fire. Is lit. There is difference. Five coins difference.',
    'You want advice? Attack. Other advice: attack also with that one.', 'If die lands in lava, is a six. House rule. Is always my die, somehow.'] },
]
const G: Keeper[] = [
  { family: 'Bramblewick', first: ['Hazel', 'Rowan', 'Ivy', 'Willow', 'Juniper'], look: 'treekeeper', lines: [
    'Money? What would I do with money? It doesn\u2019t even sprout.', 'A card for a card. The scales know. So does the squirrel.',
    'You climbed all that way! Have an acorn. It\u2019s a free acorn. They\u2019re all free acorns.', 'Everything here is on its way to somebody else. So are you, dear.',
    'The tree is nine hundred years old and has opinions about blue.', 'Put it on the scales gently. It\u2019s had one owner and he was a bear.',
    'We don\u2019t say \u201cworthless.\u201d We say \u201cundergrowth.\u201d', 'I\u2019ll take what you\u2019ve finished loving. That\u2019s how it works.',
    'Don\u2019t mind the swaying. That\u2019s only the shop.', 'Every swap leaves a ring in the wood. That\u2019s not true, but wouldn\u2019t it be nice?',
    'My cousin {cross}\u2019s place, in {crossTown}, has two trees\u2019 worth of floor. I have one tree and we\u2019re very happy.', 'Big creatures by the trunk, please. Weight limits.'] },
  { family: 'Oldacorn', first: ['Fennel', 'Linden', 'Cedric', 'Nolan', 'Eamon'], look: 'forester', lines: [
    'Mind the step. There isn\u2019t one. That\u2019s what you mind.', 'I don\u2019t buy and I don\u2019t sell. I pass along.',
    'What\u2019ll you give me for it? No, not that. Aye. Aye, that.', 'A forest is only a very patient deck.',
    'Woodpecker had the last of the commons. Marvelous corners he left.', 'I\u2019ve a fair pair of scales and an unfair pair of eyebrows. Try me.',
    'That plank has always bent like that. It\u2019s a friendly plank.', 'Tell me what you love about yours. Then I\u2019ll know what it weighs.',
    'Land enough up here for anybody. It\u2019s just mostly up.', 'I once swapped a hat for a horse for a Hurricane. I miss the hat.',
    'The leaves turn when they like. The stock turns every morning.', 'No coins on the scales, please. They make the moss sulk.'] },
]
const C: Keeper[] = [
  { family: 'Attendant', first: ['Unit Seven', 'Unit Twelve', 'Unit Forty', 'Unit Nine', 'Unit Three'], look: 'attendant', lines: [
    'WELCOME, VALUED COIN HOLDER.', 'THE MACHINE IS THE SHOP. I AM THE PERSON WHO APOLOGIZES FOR IT.',
    'IF YOUR CARD IS STUCK, DO NOT SHAKE THE MACHINE. THE MACHINE SHAKES BACK.', 'MYSTERY SLOT CONTENTS ARE A MYSTERY. EVEN TO THE SLOT.',
    'YOUR SATISFACTION HAS BEEN RECORDED AS A NUMBER.', 'GRADING IS PAINLESS. FOR THE CARD. I CANNOT SPEAK FOR YOU.',
    'EXACT CHANGE IS APPRECIATED. INEXACT CHANGE IS ALSO APPRECIATED, AND KEPT.', 'I WAS BUILT TO SMILE. THIS IS IT.',
    'THERE IS ANOTHER UNIT IN ANOTHER TOWN. WE HAVE NEVER MET. WE SEND EACH OTHER BOLTS.', 'PLEASE STAND CLEAR OF THE FLAP. THE FLAP HAS NO SENSE OF HUMOR.',
    'THE HUM IS NORMAL. IT IS WHEN IT STOPS HUMMING THAT WE ALL LEAVE.', 'NO COLOR IS PREFERRED HERE. GRAY IS NOT A COLOR. IT IS A POLICY.'] },
  { family: 'the Mechanic', first: ['Sprocket', 'Gauge', 'Lumen', 'Nickel', 'Beryl'], look: 'mechanic', lines: [
    'I only came to fix a hinge. That was eleven years ago.', 'Turn the handle, love. If it sticks, say something nice to it.',
    'There are four thousand capsules in there and I\u2019ve been told not to say how many are socks.', 'It grades to three decimals. Nobody has ever needed three decimals.',
    'Hear that rattle? That\u2019s either a rare or a bearing.', 'It wrote me a poem once. It was mostly prices.',
    'The Attendant models are very polite. I do hands-on.', 'I oil it, it hums, you pay. It\u2019s an ecosystem.',
    'Don\u2019t press the red one. There isn\u2019t a red one. If you see a red one, come and get me.', 'It gave somebody a sandwich last week. Still warm. We don\u2019t stock sandwiches.',
    'A ten? I\u2019ve seen one ten. We all stood round it. Someone wept.', 'If it says you\u2019re a fake, take it as constructive.'] },
]

/** By the land's number, for each of its two sorts of store. */
export const KEEPERS: Record<number, Keeper[]> = { 0: W, 1: U, 2: B, 3: R, 4: G, 8: C }

/** What the stores of a land are called, one to a town. */
export const NAMES: Record<number, string[]> = {
  0: ['The Long Table', 'The Squared Deck', 'Banner & Bracket', 'The Fair Shuffle', 'First Strike Hall', 'The Fourth Copy', 'Good Order', 'The Sunday Guild', 'Vigilance House', 'The Honest Cut'],
  1: ['Low Tide Lots', 'The Damp Sleeve', 'Going, Going, Gull', 'The Drawn Card', 'Third Time Tide', 'The Floating Counter', 'Untapped Islands', 'Bubble & Bid', 'The Leaky Vault', 'Deep Draw'],
  2: ['No Questions', 'The Second Owner', 'Moulder\u2019s', 'The Graveyard Shift', 'Slightly Foxed', 'The Back of the Cart', 'Lost & Pawned', 'The Bent Raven', 'Unclaimed', 'Three Bronze Balls'],
  3: ['Hammer & Dice', 'The Hot Table', 'Haste Makes', 'The Singed Corner', 'Burnt Commons', 'Anvil Odds', 'Double or Cinders', 'The Smoking Deck', 'Sparks & Sons', 'First to Shout'],
  4: ['The Swapping Bough', 'Leaf for Leaf', 'The Mossy Binder', 'Up & Over', 'Fair Branch', 'The Turning Leaf', 'Nest of Commons', 'Acorns Accepted', 'The Long Climb', 'Root & Trade'],
  8: ['Slot Seven', 'Insert Coin', 'The Flap', 'Vend 8', 'Push to Begin', 'Exact Change'],
}
