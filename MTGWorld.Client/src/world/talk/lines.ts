// What people say, by what it is about (facts.ts says when, and fills the blanks). A line is for anybody, or for those of some
// trades, who prefer it. Two sentences are the most that go into a balloon. Nothing is said that facts.ts hasn't seen to be so:
// what is only made up is about the speaker, and never about the world.
//
// {way} is how far and which way, as in "a short walk north of here"; {foe} has its article, as in "the Craw Wurm".

export type Line = string | { by: string; say: string }
const by = (trades: string, ...lines: string[]): Line[] => lines.map(say => ({ by: trades, say }))

export const LINES = {
  // What the player has done.

  won: [
    'You’re the one who beat {foe} by {near}. We heard the shuffling from here.',
    '{foe} went home without a card, they say, and that was you. It’ll have told its mother it lost it.',
    'I’d been going the long way round because of {foe}. Now I can be late for other reasons.',
    'So {foe} can be beaten. I’ve owed somebody a bun on that since spring.',
    ...by('Hunter', 'I found the tracks where you beat {foe}. Yours stood still, and the others went home.'),
    ...by('Watch', 'I’ve crossed {foe} off my list, on account of you. It’s a much nicer list now.'),
    ...by('Child', 'I’m going to be you when you beat {foe}! My friend has to be {foe}.'),
    ...by('Minstrel', 'I’m at the verse where you beat {foe}. Nothing rhymes with it, so you win by {near} instead.'),
    ...by('Healer', '{foe} came by with a bruised pride. I gave it soup, and told it that you’re like that with everyone.'),
  ],
  wonCard: [
    'Is it true you have the {card} that {foe} used to carry? I only want to know how it smells.',
    'You took a {card} off {foe}! I’d have been happy with an apology.',
    '{foe} is telling everybody that it lent you that {card}. Nobody believes it.',
    ...by('Card Trader,Shopkeeper', 'A {card}, straight from {foe}. That’s what I call knowing where a thing has been.'),
    ...by('Smith', 'Bring me that {card} you had from {foe}, if it’s bent. They never hold them by the edges.'),
  ],
  wonGrown: [
    '{teller} from {from} tells it that you beat {foe} with your eyes shut. I said one eye, surely.',
    'They have it from {teller} in {from} that {foe} begged you for mercy, in rhyme. I’d like to hear the rhyme.',
    'You beat {foe}, and by the time {teller} had told it in {from} there were two of them. There’ll be three by supper.',
    'In {from} {teller} says you beat {foe} on the first turn. I said there’s no need to be rude about it.',
  ],
  wonTall: [
    'It’s reached us from {from} that {foe} was as big as a mill, and you had a spoon. {teller} swears by the spoon.',
    'So you’re the one! {teller} over in {from} says you beat nine of {foe}, on a bridge, on fire.',
    '{teller} in {from} says that {foe} wept, and that you lent it your hat. It’s the hat I believe.',
    'I had it from {from} that you beat {foe} asleep. {teller} didn’t say which of you.',
  ],
  streak: [
    'That’s {n} in a row now, isn’t it? They’ve stopped taking bets on you, and started taking bets on when.',
    '{n} won, one after another! Leave some for the rest of us, will you, as I’d hoped to beat something one day.',
    ...by('Minstrel', 'You’ve won {n} running, and I’ve only {n} verses. Do lose one, for the shape of it.'),
    ...by('Elder', '{n} running, they tell me. I had {n} once, and then I met somebody’s aunt.'),
  ],
  lost: [
    'I heard about you and {foe}. It’s all right, it does that to everybody.',
    '{foe} is walking about as if it had won something. Well, it did.',
    'Nobody here laughed when they heard about {foe}. One person laughed, and we’ve spoken to him.',
    ...by('Healer', 'You lost to {foe}, they tell me, and it shows round the eyes. Soup, and then go again.'),
    ...by('Elder', 'So {foe} beat you. The road goes past it twice, once each way, and that’s all the wisdom I have.'),
    ...by('Child', 'My sister says {foe} beat you! I hit her with a turnip.'),
  ],
  lostCard: [
    'I’m sorry about your {card}. {foe} won’t even know what it does.',
    '{foe} has your {card}, and it’s been showing it to the ducks.',
    'They say your {card} went off with {foe}. It’ll be somebody’s bookmark by now, poor thing.',
    ...by('Card Trader,Shopkeeper', 'You lost a {card} to {foe}, I hear. There are others in the world, and I’m saying that as a friend with a shelf.'),
  ],
  slump: [
    '{n} lost in a row, is it? Two more lands in the deck, I always say, and I’ve never once been thanked.',
    'We’ve heard. That’s {n} now, and the next one is due to go your way, or the one after.',
    ...by('Smith,Marshal', '{n} losses running. When a thing keeps bending the same way, you take it apart and look: that’s decks as well.'),
    ...by('Baker,Innkeeper', 'After {n} like that, sit down and eat something. You can’t mulligan on an empty stomach.'),
  ],
  guardianFell: [
    '{guardian} beaten, and {place} is open! I’d packed for this {years} years ago, and now nothing fits.',
    'You beat {guardian}! My whole family has walked over to {place} just to go through it and come back.',
    'They say {guardian} shook your hand at {place}. I’d have asked for that in writing.',
    'There’s a draft from {place}, now that it’s open. It smells of somewhere else, and I like it.',
    'You did it! {guardian} has stood aside, and there’s a queue at {place} already, and a man selling buns to it.',
    'My aunt always said she’d see what’s past {place} when {guardian} lost. She’s looking for her good boots now.',
    'So {guardian} can be beaten. I’ve told the children, and now they all want a deck.',
    'We heard the cheer from {place} all the way here, or it was geese. Either way, well done about {guardian}.',
    'I lost a coat to {guardian} once, on a bet. If you go back by {place}, you might ask.',
    'They’re already telling it wrong, you and {guardian}. In the one I heard, you had a horse.',
    ...by('Card Trader,Shopkeeper', 'Since you beat {guardian}, everybody wants to know what was in your deck. I say I’m not at liberty, as I don’t know.'),
    ...by('Baker,Innkeeper', 'There’s a bun named for you, since {guardian}. It’s the one that looks as though it might win.'),
    ...by('Traveler', 'I’ve been waiting on {place} so long that I’d named the bars. Thank you for {guardian}.'),
    ...by('Watch', '{guardian} has stood down at {place}. I saluted, and then I went behind the wall and danced a bit.'),
    ...by('Minstrel', 'Everybody wants the one about you and {guardian}. I’ve only had time to do the hat.'),
  ],
  lordFell: [
    'You beat {guardian}, in {place}, at home! I wouldn’t beat my uncle at home.',
    '{guardian} lost, and all of {place} heard it. They’ve been very quiet and polite up there since.',
    'Is it true that {guardian} plays with a card up the sleeve? Then it’s you who should have the chair.',
    ...by('Elder', 'I never thought I’d live to see {guardian} beaten. I’d told people so, and now I owe them.'),
    ...by('Child', 'Did {place} have a dungeon with a moat? Did {guardian} CRY?'),
  ],
  setOut: [
    '{set} is out, and that’s your doing. My cousin has bought six packs and won’t come to the door.',
    'Everybody has a card out of {set} to show me. I say “ooh,” and I’ve started to mean it.',
    'I opened a pack of {set}, and I’ve read one of the cards four times. I’ll get there.',
    ...by('Card Trader,Shopkeeper', 'Since {set} came out I’ve hardly sat down. If you see {guardian}, say no hard feelings from me.'),
    ...by('Elder', '{set}, they call it. In my day there was one set, and you knew where you were, and it was wrong.'),
  ],
  setRoams: [
    'There’s a kind of beast about since {set} came out. I saw {creature}, {way}, as large as its card and a good deal closer.',
    'Did they have {creature} before {set}? There’s one {way}, and I’d remember.',
    ...by('Hunter', '{creature}, {way}: that’s out of {set}, and it hasn’t learned to be afraid of anybody yet.'),
    ...by('Child', 'There’s {creature}, {way}! It’s in my pack too! It’s bigger outside!'),
  ],
  dungeonDone: [
    'You came back out of {place}! We’d started on the nice things to say about you.',
    '{boss} beaten, right at the bottom of {place}. I’ve been to the top step, and I tell people about that.',
    'It’s gone so quiet in {place} since you were there. You could take the children, if you didn’t like them much.',
    ...by('Elder', 'My father went into {place} with a lantern and a sandwich. If you saw a lantern, that was his.'),
    ...by('Smith', 'So {place} is cleared out, and {boss} sent packing. And you kept an edge on that blade, too.'),
  ],
  castleFell: [
    'You beat {boss} in {place}! They were at supper, too, I heard.',
    '{place} without {boss} is only a cold house with a flag. Somebody will want it.',
    'I hear {boss} asked you for a receipt. That’s {place} all over.',
  ],
  savedHere: [
    'That was {foe} at our gate, and then it was you, and then it was nobody. It’s been lovely.',
    '{town} is on your side now, you know. We had a vote, and the goat was talked round.',
    'You sent {foe} packing! We’ve put your name on the bench, and the bench by the bad side of the well.',
    ...by('Baker', 'There’s a bun named after you, since {foe}. It’s a bit tough, and people come back for it.'),
    ...by('Watch', 'I was just about to deal with {foe} myself. I’d got as far as my left boot.'),
    ...by('Child', 'I saw you beat {foe}! I was under the cart! I wasn’t scared, I live there!'),
  ],
  savedThere: [
    'I’ve family in {town}, or near enough. That was a kind thing you did about {foe}.',
    '{town} can’t stop talking of how you saw off {foe}. We’ve only a goose here, but it’s yours to try.',
    '{foe} came by on the way home from {town}, and it was limping. It asked us not to mention you.',
    ...by('Traveler', 'I came through {town} after {foe} had gone. They’ve swept the gate and hung your picture, a little crooked.'),
  ],
  failed: [
    'They waited for you in {town}, they say, all three days of it. {foe} went off with the good spoons.',
    'Word is that {town} paid {foe} to go away. They don’t say your name there, but they leave a gap where it goes.',
  ],
  courier: [
    'You caught a courier! I ran after one once, and I’m still a little out of breath.',
    'That courier you caught by {near} was carrying my cousin’s post. Don’t say sorry: it was bills.',
    ...by('Hunter', 'By {near}, was it, that courier? They trip on the flat, never on the hill, and now you know as well.'),
    ...by('Child', 'You CAUGHT one? Did it squeak?'),
  ],
  robberBeat: [
    '{robber} got a hiding last time it was dark, I hear. I counted my spoons, and I’d one more than before.',
    'You saw off {robber}! I’ve only ever met them from the inside of a cupboard.',
    ...by('Watch', '{robber} is on my list, underlined. I’ve put a small star next to it, for you.'),
    ...by('Innkeeper', 'Half my guests came in robbed, until you had a word with {robber}. They tip better now.'),
  ],
  robbed: [
    '{robber} had something off you in the dark, didn’t they? They had my left curtain.',
    'It happens to everybody once. {robber} left my aunt a thank-you note, and the ink was hers.',
    ...by('Watch', 'I’d have arrested {robber}, only I’d gone in, as it was dark. The night market is where it’ll turn up, if it does.'),
    ...by('Innkeeper', 'You met {robber}, and I had a bed free. I’ll say no more about it, and it’s five coins.'),
  ],
  carried: [
    'They carried you in to {town} the other morning. You were saying “no blocks,” quite politely.',
    'You had a bad night on the road, I heard. In {town} they drew lots for who took the feet.',
    ...by('Healer', 'Somebody brought you in to {town}, all in one piece. Next time leave by daylight, and so will they.'),
  ],
  fell: [
    'You went through the planks by {near}, didn’t you? We rate them, and that was a seven.',
    'There’s a you-shaped hole by {near}. The fish have been asking about it.',
    ...by('Fisher', 'I heard the splash by {near}. I’d just told the fish that it was quiet here.'),
    ...by('Child', 'Do the falling in again! By {near}! My friend missed it!'),
  ],
  sneezed: [
    'You came out of {place} rather faster than you went in. Bless her.',
    'She’s awake in {place}, then, or her nose is. There’s soot on everything I hung out.',
    ...by('Weaver', 'That soot won’t come out, not from {place}. Call it gray and hold your head up.'),
  ],
  sung: [
    'You played the tune back to the stones, at {place}, and they liked it. They’ve been humming it at us since.',
    ...by('Minstrel', 'I’ve played at {place} for years, and nothing. You hit the stones with a sword, and they join in.'),
    ...by('Elder', 'The stones sang back to you at {place}, did they? They haven’t done that since I had knees.'),
  ],
  found: [
    'Somebody told me you found a {card}, in {place}. I’ve looked in there twice, and all I got was told off.',
    'A {card}, just lying in {place}! I lose things as well, only never upward.',
  ],
  draftWon: [
    'You won the draft in {town}! With cards you’d never met before, and in front of people.',
    'They’re still talking about your {set} draft in {town}. Mostly about what they passed you.',
    ...by('Card Trader,Shopkeeper', 'So you took the {set} draft in {town}. The secret is to look disappointed at every pick, isn’t it?'),
  ],
  draftLost: [
    'How was the draft in {town}? No, I can see how it was.',
    'You drafted {set}, over in {town}. It’s not whether you win, it’s what you were passed, and I’m sorry.',
  ],
  sold: [
    'I heard that you sold a {card} to {keeper} in {town}. By now it’ll be in the window, with a story.',
    '{keeper} in {town} is telling everybody about your {card}. You had {n} coins for it, and that’s not the part being told.',
  ],
  bought: [
    'You gave {n} coins for a {card}, in {town}? I’d want it to come with a house.',
    '{keeper} in {town} is very happy about you and that {card}. That sort of happy is never free.',
  ],
  hallWon: [
    'You beat {foe} at the Duelists’ Hall in {town}. They’ve moved the straw one up to second.',
    '{foe}, in the hall at {town}, wants another go at you. They’ve put it on the wall.',
  ],
  hallLost: [
    '{foe} in {town} says you’re the nicest person to beat. I’d take that somewhere and look at it.',
  ],
  bounty: [
    'You’re the one who saw to “{bounty}” in {town}. Somebody ought to, I’d said, and I’d looked round, and gone in.',
    'They’ve taken “{bounty}” down off the board in {town}. It’s just a clean square now, and four pin holes.',
  ],

  // What goes on.

  threatHere: [
    'Did you see it, by the gate? {foe}, going through our post, with {days} left before we have to be nice to it.',
    '{foe} is out there by the gate. Somebody ought to have a word with it, somebody with a deck.',
    'I went out for milk, and {foe} asked me for a toll. {days} more of this, and we’ll have to pay it to go.',
    ...by('Watch', '{foe} is at the gate, and I’m keeping an eye on it. From here, through this small hole.'),
    ...by('Child', '{foe} is at the gate! If you beat it, can I have a go on it?'),
    ...by('Elder', 'We’ve seen worse than {foe} at that gate, and we’ve {days} to remember what we did about it.'),
  ],
  threatThere: [
    '{town} is in trouble, {way}: {foe}, right at the gate. They’ve {days} left, and all we could send was advice.',
    'A runner came from {town}, out of breath. {foe} is at their gate, and they can hold out for {days}.',
    ...by('Traveler', 'I’d have stopped in {town}, only {foe} was at the gate. I give them {days}, and I’m an optimist.'),
    ...by('Watch', 'Between watchmen, {town} is in a bad way with {foe}. {days}, and it’s {way}.'),
  ],
  oursNow: [
    'We’re {by}’s now, it seems, the whole of {place}. They’ve been round about the hedges.',
    'New banners at {castle}, and they’re {by}’s. I’d only just finished sewing the last ones.',
    '{place} went over to {by} in the night. The mud’s the same, but it’s expected to try harder.',
    ...by('Farmer', 'It’s {by}’s field now, all of {place}. The turnips haven’t been told.'),
  ],
  taken: [
    'Have you been to {place}? It’s {by}’s now, and my aunt had only just learned the old anthem.',
    'So {by} has {place}. I’ve turned my map the other way up, and it’s still so.',
    '{by}’s flag is up on {castle}, if you go that way. They ironed it first, or somebody did.',
    ...by('Traveler', 'I went to sleep in {place}, and I woke up in {by}’s. Same ditch.'),
  ],
  muster: [
    '{by} is after {place}, they say. If somebody beat {n} of theirs they’d go home, and I’m only saying it near you.',
    'There are {by}’s campfires all round {place}. They’ve been practicing looking surprised.',
    ...by('Watch', '{by} is gathering round {place}. {n} of them beaten would put them off, by my count, and I’ve counted from up a tree.'),
    ...by('Hunter', 'The game’s gone out of {place}, as {by}’s lot are all over it. It’d take {n} fewer for them to lose heart.'),
  ],
  quiet: [
    'There’s nobody about in {place}. You can hear the grass, and I think that was your doing.',
    'Something will move into {place}, you mark me. Empty places don’t stay empty.',
    ...by('Hunter', 'You’ve hunted {place} right out. I went for an hour, and I met one beetle, and it was leaving.'),
  ],
  guests: [
    'Don’t go into {place}, or do, you’re the one with the deck. {by} has let the big ones out there.',
    '{place} was empty, and now {by}’s largest have moved in. They’ve not been round to say hello.',
    ...by('Hunter', 'I know the tracks in {place}, and those aren’t them. {by} has sent the big ones, a size up from what you beat.'),
  ],
  shaken: [
    '{castle} has no lord tonight. By morning somebody will have it, and I’ve a cousin who’s been measuring the windows.',
    'Nobody’s in at {castle}, and all the neighbors know. {place} will be somebody else’s by breakfast.',
  ],
  marketSoon: [
    'There’s to be a night market, {way}. Go after dark, and don’t tell them who told you.',
    'They’re putting up lanterns tonight, not far from {town}, {way}. My gran bought her knees there.',
    ...by('Baker,Innkeeper', 'Old Ladle’s soup is on tonight, {way}. I don’t ask what’s in it, and I’m in the trade.'),
    ...by('Card Trader,Shopkeeper', 'If you go to the night market, {way}, look hard at whatever Honest Abel shows you. He’s called that because somebody had to be.'),
    ...by('Child', 'There’s a market in the DARK tonight, {way}! I’m not allowed! Tell me everything!'),
  ],
  marketWas: [
    'Did you see the lanterns last night, by {town}? This morning there’s only flat grass, and one button.',
    'The night market was over by {town}. Whatever I bought there, it’s gone by day, and so are my coins.',
  ],
  learned: [
    'There’s {creature}, {way}, with a rosette on. It’s been studying, and I don’t think that’s fair.',
    'Mind {creature}, {way}, the one with the ribbon. It knows what the new cards do, and that’s more than I do.',
    ...by('Marshal,Elder', '{creature} has learned a thing or two out of the later sets. You’ll know it by the rosette, {way}.'),
  ],
  prowls: [
    'There’s {creature}, {way}. I waved, and then I thought about it, and ran.',
    'If you go out, there’s {creature} about, {way}. It looked at me as though I were a snack with opinions.',
    'My washing’s gone, and {creature} has been seen, {way}. I’m not saying anything, I’m only putting them side by side.',
    ...by('Hunter', '{creature}, {way}. It has the wind behind it, and I’d go round the other side.'),
    ...by('Farmer', '{creature} has been at my hedge, {way}. It didn’t eat any of it, it only leaned.'),
    ...by('Watch', 'I’ve written it down: {creature}, {way}. Under “doing” I put “standing there.”'),
    ...by('Traveler', 'I passed {creature} on my way in, {way}. We both pretended to be somebody else.'),
  ],
  shinyOut: [
    'Something’s about that’s all the wrong colors, and it glitters. My neighbor saw it, and she’s had to lie down.',
    ...by('Hunter', 'There’s {creature} out there that shines like a new coin. In thirty years I’ve seen one, and I missed.'),
  ],
  gateShut: [
    '{place} is shut, {way}, and {guardian} sits in front of it. You’d have to win your way through.',
    '{guardian} won’t let anybody past at {place}. I tried asking nicely, and I tried a pie.',
    'They say {guardian} cheats, and tells you so first. That’s manners, at {place}.',
    ...by('Traveler', 'I’ve been turned back at {place} four times, by {guardian}. We’re nearly friends.'),
    ...by('Marshal', 'You’ll want twenty life’s worth of a deck for {guardian}, not a quick one. That’s {place}, {way}.'),
  ],
  lordSits: [
    '{guardian} sits in {place}, {way}. They say you can walk right in, and it’s only the walking out.',
    'My cousin delivers to {place}, and has seen {guardian} from behind. That was plenty.',
    ...by('Marshal', '{guardian} hasn’t lost in {place} since they put the roof on. Go when your deck does the same thing twice running.'),
    ...by('Elder', 'I played {guardian} once, up in {place}. I had the better hand, and I still have most of it.'),
  ],

  // Odd things that stand about.

  dungeonThere: [
    'There’s {place}, {way}. I dropped a coin down it, and somebody threw it back.',
    'You’ll have seen the way down into {place}, {way}. They say there’s a chest at the bottom, and somebody sitting on it.',
    'Whatever’s in {place} doesn’t come out, and I think that’s very decent of it. It’s {way}.',
    ...by('Watch', 'I’ve been to the door of {place}, {way}. I listened, and I came home, and in the watch we call that a thorough look.'),
  ],
  crypt: ['They’ve bells in {place}, {way}, and saints in the walls, who have been bored for years. Play them something.', 'There are bells down in {place}, {way}. Somebody small plays you a tune, and he’s very hurt if you get it wrong.', ...by('Minstrel', 'If you go down {place}, {way}, take a good ear with you. There’s a cantor in there who wants his tune played back.')],
  library: ['You turn a wheel in {place}, {way}, and the water comes up, and then you can walk over the bookcases. I didn’t design it.', '{place} went under years ago, and it’s still open, {way}. The books have learned to fly, so mind your hair.', ...by('Fisher', 'I hooked a book out of {place}, {way}. It was overdue, and it bit me.')],
  catacomb: ['Follow the little flame in {place}, {way}, and don’t overtake it. It’s shy, and the floor’s shyer.', 'There’s one light in {place}, {way}, and it walks ahead of you. Stay by it, as there isn’t always a floor.', 'A flame knows the way through {place}, {way}. The skulls turn round to look at whoever’s behind it.'],
  foundry: ['They’re making something in {place}, {way}, and they’ve been at it for years. There was a small tin one of me on the belt.', 'Nobody ever told {place} to stop, so it hasn’t, {way}. Step where it’s dark, and be off before it glows.', ...by('Smith', 'I did a week in {place}, {way}, before I had this forge. It’s all in the timing, and I’ve one short eyebrow.')],
  cellar: ['There are three sorts of sleeping door in {place}, {way}. One yawns, one wants a knock, and one only opens if you stand quite still.', 'Something in {place} mumbles, {way}. If it’s the door, wait until it yawns, and if it’s a turnip, just go round.', 'The doors are asleep in {place}, {way}. Listen to what they mumble, and you’ll know how to wake them.', ...by('Farmer', 'My turnips came from {place}, {way}. I didn’t pick them, they followed me out.')],
  archive: ['They’ve a reading room on rails in {place}, {way}. It goes no further than you’re filed for, so look in the drawers.', 'In {place}, {way}, they file the rooms. You get in one and pull a handle, and it’s put away with you inside.', ...by('Elder', 'I went into {place}, {way}, to look up my own age. They’d filed me under “pending.”')],
  den: ['There’s a dragon asleep in {place}, {way}. Walk while she snores, and stand still when she stops.', 'You’ll want soft shoes for {place}, {way}. She isn’t cross when she wakes, she only sneezes.', ...by('Child', 'There’s a DRAGON in {place}! She’s asleep, and I’ve heard her, and I only screamed a bit!')],
  hiveShut: ['There’s a hill that hums, {way}, with a lid on. I knocked, and it stopped, and I’ve not slept well since.', 'Something’s counting to one, under {place}, {way}. It never gets to two.'],
  hiveOpen: ['{place} has its lid off, {way}. Whatever you do to one of them in there, you’ve done to all of them.', 'It’s all one voice, down in {place}, {way}. It asked after me, by name, and I went home.'],
  ringGuarded: ['You could hear a hum from {place}, once, {way}. Then something sat down in the middle, and it’s been sulking since.', 'If you go by {place}, {way}, there’s somebody standing guard. Nobody asked them to, and the stones are very polite about it.', ...by('Minstrel', 'There’s music in {place}, {way}, but somebody’s standing on it. See them off, and listen.')],
  ringAwake: ['Stand in the middle at {place}, {way}, and the stones will sing to you. They’d like it back, if you’ve something to hit them with.', ...by('Minstrel', 'Five of the stones can sing, at {place}, {way}. Play it back to them in the right order, and don’t rush.')],
  ringSung: ['There’s singing at {place} again, some evenings, {way}. It’s your tune they do.', ...by('Weaver', 'I put {place} into a scarf, from the day that the stones sang for you. It’s mostly gray, but you can feel it.')],
  scarecrow: [
    'There’s a scarecrow by the road, {way}, called {name}. He asks riddles, and he’s got all day.',
    '{name} knows a good deal for somebody stuffed with straw. He’s by the road, {way}, and he’d be glad of the company.',
    ...by('Farmer', 'I put {name} by the road, {way}, to scare the crows. They sit on him and he tells them riddles.'),
    ...by('Child', '{name}’s riddles are really hard! He’s {way}, and you have to shout, he’s got hay in!'),
  ],
  roadCat: [
    'If you see a cat by the road, {way}, that’s {cat}. You’re to say hello, or it goes in a book.',
    '{cat} sits by the road, {way}, and lets people go by. I had to wait a while.',
    ...by('Child', '{cat} lives by the road, {way}! If you pet it three times, it’s yours for a bit!'),
  ],
  roadCatMet: ['{cat} came by smelling of you. You’ve been petting it, out by the road, and don’t say you haven’t.', 'I hear that you’ve met {cat}. It speaks well of you, or it did yesterday.'],
  townCat: [
    '{cat} over there owns the square. We’re only allowed to keep shops on it.',
    'Have you been introduced to {cat}? It’s the one who isn’t looking at you.',
    ...by('Fisher', '{cat} waits for me every evening, and it isn’t for me.'),
    ...by('Innkeeper,Baker', '{cat} has breakfast with me, and then with next door, and then again in the square. We only found out at a wedding.'),
  ],
  otherCat: ['They’ve a cat in {town} called {cat}. Ours has been told, and is pretending not to mind.', 'If you’re ever in {town}, give {cat} a scratch from me. It won’t know who, but it’ll allow it.'],
  jetty: [
    ...by('Fisher', 'They’re biting off the jetty, {way}. Wait until it goes right under, and don’t tug at a nibble.', 'I caught a boot off the jetty, {way}, and next day I caught the other one. I’ve told the fish I’m full up.'),
    'There’s a jetty, {way}, with a line anybody can use. I sat there a whole day, and caught a cold and a kettle.',
  ],
  gallery: [
    'You’ll have seen our gallery, where the chapel ought to be. The sign says don’t jump into the paintings, and there’s nobody in there to stop you.',
    'The attendant in our gallery went in after somebody, and I mean in. Take a run at the middle one, and tell me.',
  ],
  galleryThere: ['They’ve a gallery in {town}, {way}, where we have the chapel. People go in to look, and some come out with wet hair.', ...by('Weaver', 'There’s a painting in the gallery at {town} that you can fall into. I only wanted to feel the brushwork.')],
  well: ['Ask our well something, if you’ve a question about a card. It answers, and it’s a little smug.', ...by('Healer', 'Drop a coin in the well, and it gives you advice. It’s more than I get for one.'), ...by('Child', 'The well TALKS! It knows all the cards, and it won’t say whose voice that is!')],
  hatter: ['Have you been to the hatter, there on the square? There’s one with a propeller, and I’ve only just been stopped from buying it.'],
  chest: ['There’s a card in a chest in one of these houses. I live here, and I’m not to say which, and nobody’s told me.', ...by('Watch', 'People will go into other people’s houses, after that chest. One of them has a card in, so I can’t even blame them.')],
  lying: ['You’re looking for {thing}, aren’t you? Try {way}, and be kind to whatever small thing is sitting beside it.', ...by('Hunter', 'I saw something, {way}, that could be {thing}. A little creature was keeping it warm, so I let it be.')],

  // Other people, elsewhere.

  colleague: [
    'Do you know {name}, the {trade} in {town}? People say we ought to meet, and people say it to {them}, too.',
    'There’s another {trade} in {town}, {name}. We nod at each other, on market days, over a great distance.',
    'If they tell you in {town} that {name} is a better {trade} than I am, ask who told them. It was {name}.',
    '{name} in {town} does the same work as I do, and {town} is {way}. That’s about the right distance.',
  ],
  keeperThere: [
    'The card shop in {town} is called {shop}, and {keeper} keeps it. Prices are never the same as here, so look before you sell.',
    '{keeper} of {shop}, in {town}, once looked at a card of mine for an hour and said “no.” I’ve never felt so respected.',
    'If you’ve something to sell, ask at {shop} in {town} as well, {way}. {keeper} will say it’s worthless, and that’s how it begins.',
  ],
  hostThere: [
    'If you’re in {town} after dark, {keeper} at {inn} will find you a bed. Say I sent you, and it’ll still be five coins.',
    'I slept at {inn} once, over in {town}. {keeper} snores for the whole house, and it’s included.',
  ],
  smithThere: ['{keeper} in {town} got a crease out of my best card, and never said a word about how it got there.', 'Take a bent card to {keeper}, the smith in {town}, {way}. It comes back flat, and a little ashamed.'],
  elderThere: ['{keeper} in {town} remembers everything, and in order. Go on a day when you’ve nothing else to do.'],
  marshalThere: ['{keeper} runs the Duelists’ Hall in {town}. It’s a card each on the table, and no crying on the felt.', 'I was asked to leave the hall in {town}, by {keeper}. I’d won, and I may have danced.'],
  collector: ['{name} in {town} collects {what}, and nothing else. If you’ve two or three to spare, there’s a swap in it.', 'You’ve cards you don’t want? {name}, over in {town}, wants {what}, and will tell you why, at length.'],
  neighbor: [
    'Have you talked to {name}, the {trade}? Everybody here has, and it’s somebody else’s turn.',
    'You see {name} over there? That’s the one to ask about anything, and then ask me whether it’s so.',
    '{name} says you’ve an honest face. {name} says that about the goat, too.',
  ],
  mate: [
    'I’d be winning, only {name} is thinking. {name} has been thinking since the soup.',
    'Don’t play cards with {name}, over there. I’m not saying anything, I’m only counting my lands.',
    '{name} and I come here every day and disagree. It keeps us both young.',
    'That’s {name}, over there. We’ve been about to leave for an hour.',
  ],
  ownShopHere: ['Your {shop} has done wonders for that end of the street. People stop, and they look in, and some of them have coins.', ...by('Card Trader,Shopkeeper', 'So {shop} is yours. I’ve been past twice to look at your prices, and I shan’t say what I thought, but I went twice.')],
  ownShopThere: ['Aren’t you the one with {shop}, over in {town}? My neighbor came home with a bag, and won’t say.', 'I’m told there’s a shop in {town}, {shop}, and that it’s yours. Do you do hats?'],
  wish: ['There’s a {card} in the shop at {town}. I heard that somebody’s been wishing for one, and you’ve gone pink.'],
  pet: [
    'Is that {foe}, only small? {pet}, is it, and does {pet} bite, or only look as if it had thought of it?',
    '{pet} followed you all this way! I’ve a dog who won’t follow me into the kitchen.',
    'I’ve seen {foe} the size of a barn, and it chased me up one. I like {pet} much better.',
    ...by('Child', 'Can I hold {pet}? I’ll give {pet} back! I’ll nearly certainly give {pet} back!'),
    ...by('Healer', '{pet} looks well, for {foe}. Whatever it’s eating, I’d stop letting it choose.'),
    ...by('Hunter', 'I’ve hunted {foe} for years, and you’ve got one on a walk. Hello, {pet}, no hard feelings.'),
  ],
  mat: ['I saw that playmat of yours, “{mat}.” It’s a shame to put cards on it.', ...by('Weaver', '“{mat},” that’s the playmat you lay out, isn’t it? It’s good close work, and somebody’s put a mug on it.')],
  seenTowns: ['That’s {n} towns you’ve been to now, somebody’s counted. I’ve been to one and a half.', ...by('Traveler', '{n} towns, for you? You want to turn a spoon over in each one, it’s how you know you’ve been.')],
  bedtime: ['It’s getting on for dark, and {inn} has a bed for five coins. The road’s the same at night, but it’s less honest.', ...by('Watch', 'Inside before the lamps go up, if you would. The ones who come out then don’t play cards, they take them.')],
  linked: ['{town} looks after you, on the road. It’s only a little, but it’s one more life than you’d have otherwise.', 'It’s you! We’ve a verse about you, and it doesn’t rhyme, but it means well.'],

  // What they are to each other (who.ts). ask is said by either end to begin with, and sends word to the other; carried is said by
  // whoever gets that word, and back by the one who sent it. {kin} and {gran} are what the other is to the speaker, {craft} is what was learned.

  kinAsk: [
    'My {kin} {name} is in {town}, {way}. We fell out over {about}, so say hello from me, but not warmly.',
    'If you get to {town}, look in on {name}, my {kin}. Say that we still talk about {about}, and who started it.',
    '{name}, my {kin}, moved to {town} {years} years ago, after that business about {about}. If you’re passing, say I’ve kept the room.',
  ],
  kinCarried: [
    '{name} sent you! My own {kin}, and after all that about {about}; say hello back, and not a word more.',
    'You’ve come from {name}, in {town}! Tell my {kin} that I’m well, and that I was right about {about}.',
  ],
  kinBack: [
    'You found {name}! And still going on about {about}, I expect; well, that’s how you know it’s my {kin}.',
    'So {name} says hello, and that it was all about {about}. I’ll write tonight, once I’ve calmed down.',
  ],
  grandAAsk: [
    'My grandchild {name} lives in {town}, and it’s all {about} there now. If you go by, say I’m coming for the holidays.',
    'There’s a {name} in {town} who has my nose, and my knees to come. Tell {them} the old one says less {about}, and more greens.',
  ],
  grandACarried: ['{name} said that? About me, and {about}? Tell that child I’m not crying, I’ve been at the onions.'],
  grandABack: ['You saw {name}! Taller, I suppose, and nobody told me; well, I’ll bring the bigger socks.'],
  grandBAsk: [
    'My {gran} lives in {town}, and is called {name}, and is a HUNDRED! If you go there, say I got really good at {about}!',
    'I’ve got a {gran} in {town} who does {about} better than anybody! Will you say hello from me, and not say about the window?',
  ],
  grandBCarried: ['Did {name} send you? Is it about the holidays? Is there CAKE?'],
  grandBBack: ['You told {name}! Did it go “hmph”? That means it was happy!'],
  gameAsk: [
    '{name}, the {trade} in {town}, has played me at {about} for {years} years, and I’m one ahead. Tell {them} I’m resting my good hand.',
    'If you’re ever in {town}, tell {name} it’s still not over. {years} years of {about}, and neither of us will say who’s winning.',
  ],
  gameCarried: [
    'So {name} says it isn’t over, does {name}? Tell {them} I’ve been practicing {about} against the cat, and the cat’s no fool.',
    'From {name}! One ahead at {about}, my foot; it’s one behind, and the last one was windy.',
  ],
  gameBack: [
    'Practicing, is that what {name} said? Then I’d better find somebody to lose at {about} against, quietly.',
    'You told {name}, then. I could tell, there’s been a letter, and it just says “{about}” and a date.',
  ],
  recipeAsk: [
    '{name} in {town} makes {about} too, and puts nutmeg in it. If you’re there, say we can smell it from here.',
    'Everybody in {town} will tell you that {name} makes the best {about}. Ask {them} whose recipe it was, {years} years ago, and watch the ears.',
  ],
  recipeCarried: [
    'Whose recipe it was? You’ve been talking to {name}! Tell {them} that my {about} has won a ribbon, and what has nutmeg ever done to anybody.',
    '{name} can smell it from there, can {name}? Good, then it’s done; say so, and that it’s the nutmeg.',
  ],
  recipeBack: ['A ribbon! {name} got that ribbon for coming in out of the rain, and the {about} was mine.', 'It IS the nutmeg, says {name}? I tried it last night with the curtains drawn, and don’t you ever tell {them}.'],
  partnersAsk: [
    '{name} and I had {about} together once, {years} years back. If you see {them} in {town}, say I’ve still got the sign.',
    'I used to be in business with {name}, who’s in {town} now. It was {about}, and we don’t talk about the opening day, but do say hello.',
  ],
  partnersCarried: [
    'The sign! {name} kept the sign? Say that I’ve still got the bell, and that it’d only take the two of us and {about}.',
    'You’ve met {name}, then, and heard about {about}. It was a very good idea, and it was a very wet Tuesday.',
  ],
  partnersBack: ['{name} has the bell, and I have the sign. That’s half of {about}, that is, I’d better sit down.', 'So {name} still thinks of it too. {about}, at our age; I’ve already started on the drawings.'],
  debtAAsk: [
    '{name} in {town} owes me {about}, and it’s {years} years now. If you’re that way, just look a little disappointed at {them}.',
    'You haven’t seen {name}, over in {town}? It’s only that I lent {them} {about}, and I’d like to see one of the two again.',
  ],
  debtACarried: ['It’s on its way, says {name}? For {years} years {about} has been on its way, and it’s only {way}.'],
  debtABack: ['“By spring,” says {name}, as in every one of {years} years. Thank you for looking at {them} like that.', 'So {name} knows that I know. I don’t even want {about} anymore, I’ve grown fond of being owed it.'],
  debtBAsk: [
    'I owe {name} {about}. If you’re ever in {town}, say it’s coming, and don’t say when.',
    'If a {name} in {town} asks after me, I’ve moved. It’s about {about}, and it’s only been {years} years.',
  ],
  debtBCarried: [
    'I know that look, that’s {name}’s look, you’ve brought it all the way from {town}. Say that {about} will be there by spring.',
    '{name} sent you about {about}, and don’t say no. Tell {them} I think of it every day, and that’s nearly the same.',
  ],
  debtBBack: ['You told {name}, and you’re still in one piece? Then I’ve another year to find {about}.'],
  apprenticeAAsk: [
    '{name} was my apprentice, until there was {about}. Now it’s {town}, and being {atrade}; if you’re there, say the door’s open.',
    'I had {name} here {years} years, learning {craft}. Then came {about}, and off to {town}; say I’ve kept the small apron.',
  ],
  apprenticeACarried: ['So {name} still knows which end to hold! Say it was never about {about}, and that nobody has swept that corner since.'],
  apprenticeABack: ['{name} said thank you? Then I did teach {them} something, and it wasn’t {craft}.', 'You told {name} about the door. I’ve oiled it, just in case.'],
  apprenticeBAsk: [
    'I learned {craft} from {name}, in {town}, and I left over {about}. If you’re there, say I still know which end to hold.',
    'You wouldn’t think I’d trained in {craft}, would you? {name} in {town} taught me, and still doesn’t think so either; do say hello.',
  ],
  apprenticeBCarried: ['The door’s open, says {name}? I left over {about}, but it was a good door; say thank you from me.', 'You’ve been to see {name}! I still dream about {craft}, tell {them}, and mostly I’m late.'],
  apprenticeBBack: ['{name} said it was never about {about}? {years} years I’ve been cross about the wrong thing.'],
  letterAAsk: [
    'I wrote to {name} in {town} about {about}, {years} years ago, and there’s been no answer. You might ask if it came.',
    'If you’re in {town}, would you ask {name} whether there was a letter? It was about {about}, and I’ve been listening for the post.',
  ],
  letterACarried: ['On a shelf! Tell {name} that a letter about {about} wants an answer, and not a view.'],
  letterABack: ['Second draft, is it? At that rate I’ll know about {about} in another {years} years, but it’s good to know.', 'So it did come, and {name} has been thinking. I’d rather have that than an answer, nearly.'],
  letterBAsk: [
    'There’s a letter from {name} on my shelf, about {about}, and I’ve never known what to say. If you see {them} in {town}, say it’s a very nice shelf.',
    'I’ve had a letter to answer for {years} years, from {name} in {town}. It’s about {about}, and now it’s about why I haven’t answered.',
  ],
  letterBCarried: ['The letter! It came, it came, and I only never knew what to say about {about}; tell {name} I’m on the second draft.', '{name} asked about the letter? Tell {them} yes, and sorry, and yes about {about}, too.'],
  letterBBack: ['You told {name} about the shelf, didn’t you? There’s been another letter, and it’s only one word.'],
  far: [
    '{rel} lives in {town}, on the far side of {gate}. Nothing gets past {guardian}, not even a postcard.',
    'I haven’t seen {rel} since {gate} was shut. If you ever get past {guardian}, it’s {town}, and look for the {trade}.',
    'Do you think that you’ll beat {guardian}, at {gate}? Only {rel} is on the other side, in {town}, and I’ve knitted something.',
  ],
  reunited: [
    '{gate} is open, and {town} is behind it, and in {town} there’s {rel}! I’ve had my coat on since I heard.',
    'I’ve had a letter from {rel}, straight through {gate}. The first in years, and it’s because of you and {guardian}.',
  ],
  metKin: [
    'You stopped to talk with {rel}, over in {town}. It was in the last letter, and underlined.',
    'I know who you are: {rel} wrote to me about you, from {town}. You’re shorter in the letter.',
    '{rel} says that you’ve been in {town}. I hope that you were given tea, and that you didn’t drink it.',
  ],

  // Those who keep something, among whatever else they talk about.

  inn: [
    'Room’s five coins, and soup’s included. The soup includes most things.',
    'No shuffling after midnight, if you would. People are trying to mulligan their dreams.',
    'If you can’t pay there’s hay, and it’s good hay. It’s had guests before.',
    'Things that turned up are on the shelf there. If one of them is yours, look surprised.',
  ],
  chapel: ['I light a candle for everybody who’s stuck on two lands. We go through a lot of candles.', 'We’ve a single land on the altar, in a frame. You’d be surprised who prays for a second.'],
  study: ['A gate is only a door that lost an argument. There are eight of them, and somebody at each who remembers it differently.', 'I’ve six lands on that globe, and a hole where someone kept putting their finger. That was me.'],
  hall: ['Pull up a chair with any of them. A card each on the table, the winner keeps both, and once a day is plenty.', 'You want practice with nothing at stake? There’s the straw one, and there’s a draft: ask at the poster by the card shop.'],
  nextGoal: [
    'Win a few, build a better deck, and then go and see {guardian}, at {place}, {way}. That’s who the next set is stuck behind.',
    'It’s {guardian} you want next, at {place}. That’s {way}, and there’s a whole set behind it.',
  ],
  smithy: ['Bring me one that’s creased and I’ll press it flat. It won’t forget, but it’ll stop talking about it.', 'You didn’t hear about the other end of the bench from me. It’s for cards that were never printed.'],
} satisfies Record<string, readonly Line[]>

export type Topic = keyof typeof LINES

/** The eighteen sights, by their number (toys/sights.ts): what is said to someone who has tried it, to someone who has only gone by, and to someone who hasn't seen it, who is told the way. */
export const SIGHT_LINES: readonly { seen: string[]; passed: string[]; tip: string[] }[] = [
  { seen: ['You’ll have seen the big chess board. White has nine pawns, I’ve counted, and nobody wants to be the one to say.', 'That game out there, The Problem: did you move anything? Only the bishop’s looking at our house now.'], passed: ['You’ll have passed the big chess board, {way}. Count the white pawns next time, and don’t tell them.'], tip: ['There’s a chess game out {way}, with pieces taller than you. It’s been White’s move since my gran was small.', 'They’re playing chess out {way}, and nobody’s moved since I was born. If you lean on a bishop, say sorry to him.'] },
  { seen: ['You’ve been by the feather, I can tell. You came down that last step a bit late.', 'Whoever dropped that feather hasn’t come back for it. I look up a good deal more than I used to.'], passed: ['You must have seen that feather, {way}, it’s the size of a barn. What I’d like to know is who’s cold on one side.'], tip: ['There’s a feather standing in a field, {way}, as tall as a barn. Take a wisp of it, and then jump.', 'Something large flew over once, and all it left was a feather, {way}. Hold a bit of it when you jump, and you’ll see.'] },
  { seen: ['You’ve been leaning on the sundial, haven’t you? I’d a cake in, and it came out yesterday.', 'It’s that sundial that does it, when the afternoon goes missing. I used to blame my husband.'], passed: ['You came by the sundial, {way}, and you didn’t lean on it. Thank you, I’d a pudding in.'], tip: ['There’s a sundial, {way}, that you can push. We had two breakfasts in one day, and nobody owned up.', 'Mind the big sundial, {way}. If you give it a shove it gets late, all at once, and then there’s supper to think of.'] },
  { seen: ['You’ve seen the ship in the bottle? They’ve had two mutinies in there, and it’s the same four people.', 'You tapped on the bottle, didn’t you. They write about that, and there’s nowhere to post it.'], passed: ['Did you see the bottle, {way}, and wave? They saw you, and it’s all they’ve talked about, the four of them.'], tip: ['There’s a bottle on the ground, {way}, with a ship in it, and a crew. Tap on the glass, but gently, they’ve feelings.', 'Four people live in a bottle, {way}, on a ship, and they’re not speaking. A tap on the glass is the most that happens to them.'] },
  { seen: ['That lighthouse has moved again. You’ll have seen what it’s standing on.', 'You’ve met the turtle with the lighthouse, then. We set our calendar by her, and she’s late.'], passed: ['You’ll have noticed the lighthouse, {way}, and I expect you noticed what’s under it. Everybody’s too polite to say.'], tip: ['The lighthouse is {way}, just now. It’s on a turtle, so I’d go this century.', 'If you see a lighthouse going by, that’s all right, it does. It was {way} when I last looked.'] },
  { seen: ['You’ve stood under The Wave, I heard. Weren’t you tempted to say “go on, then”?', 'That wave’s been about to break since before I was born. My mother still won’t hang out sheets.'], passed: ['You walked by that wave, {way}, didn’t you, and it didn’t break? It never does, and I still walk faster.'], tip: ['There’s a wave, {way}, that somebody told to wait. It’s waiting, and there’s a fellow on top of it having a lovely time.', 'Somebody told the sea to hold on a moment, {way}, and it’s still holding on. You can walk right up under it, if you’re that sort.'] },
  { seen: ['You’ve talked with the skull, then. Lovely manners, and I always say he lost everything but those.', 'The skull out there said good evening to me by name. Did he ask you about the rest of him?'], passed: ['You’ll have seen the skull, {way}. He says you went by without a word, and he quite understands.'], tip: ['There’s a very large skull, {way}. Say good evening, and he’ll say it back, and it’ll be the politest thing you hear all week.', 'There’s somebody very polite, {way}, and he’s only a skull. He’ll tell you good evening at any hour, and mean it.'] },
  { seen: ['You tried to blow out the candle, didn’t you? We all have, and there’s a list of who fainted.', 'It’s still lit, that candle out there. I look every night, and it sees me looking.'], passed: ['You’ve seen the candle, {way}, there’s no not seeing it. My bedroom faces it.'], tip: ['There’s a candle, {way}, as big as a house, and it won’t go out. My uncle was at it for a week, and it only leaned.', 'Try blowing out the big candle, {way}. Nobody has, and everybody’s got a cousin who nearly did.'] },
  { seen: ['That was you at the bone organ. My late aunt sang along, and she’s very late.', 'You played the organ out there, or somebody did. The whole graveyard was humming it till morning.'], passed: ['That thing you went by, {way}, with all the bones, is an organ. It’s not a fence, and somebody ought to put up a sign.'], tip: ['There’s an organ made of bones, {way}, and anybody can play it. Do the sad bit slowly, they like that, underneath.', 'If you hear music at night, it’s the bone organ, {way}. Have a go on it, they’re very forgiving, the ones who listen.'] },
  { seen: ['You’ve met the goblin with the rocket. He told me that nobody’s ever come back to complain.', 'Number One went over our roof again, and I waved. I hope that it wasn’t you on it.'], passed: ['Did you see a goblin waving at you, {way}, beside a rocket? He waves at everybody, he’s looking for a second volunteer.'], tip: ['There’s a goblin, {way}, who’ll send you up on a rocket. He can count to three, only not in that order.', 'Would you like to be somewhere else, and not mind where? There’s a goblin, {way}, with a rocket, and a very short fuse.'] },
  { seen: ['You knocked on the egg, and it knocked back, didn’t it? It does one more than you, every time.', 'Have you been at that egg? It was at five when I went, and it was enjoying itself.'], passed: ['You’ll have gone past the egg, {way}. It’s warm, it’s been warm for years, and we’ve all agreed not to be here that day.'], tip: ['There’s a dragon’s egg, {way}, and it’s warm. Knock on it, and count.', 'Have you ever been answered by an egg? It’s {way}, and it’s large, and it can count.'] },
  { seen: ['You’ve pushed the rock with one finger, everybody does. The lizard on top keeps a tally.', 'It still hasn’t fallen, that rock. I’ve a coin on it with a man who’s dead now.'], passed: ['You went under that rock, {way}, or near enough. You’re braver than me, I go round by the next valley.'], tip: ['There’s a rock, {way}, that’s about to fall. It’s been about to for ten thousand years, so I wouldn’t stand there, but I wouldn’t hurry either.', 'Push the great rock, {way}, and it’ll rock, and that’s all it’ll do. A lizard lives on it, and he keeps the score.'] },
  { seen: ['You had a go on the big swing! I saw something go over the treetops, and it was saying “higher.”', 'It lets go of you at the top, that swing. The tree says it’s an accident, and that’s every time.'], passed: ['You’ll have seen the swing on the old tree, {way}. If it was moving, and nobody on it, that’s only how it asks.'], tip: ['There’s a swing on a great old tree, {way}. Go when you’ve nothing breakable on you.', 'There’s an old tree with a swing on it, {way}, and it throws. My nephew came down in another parish, and asked to go again.'] },
  { seen: ['You’ve been on the toadstool, and don’t tell me you haven’t. You’re still going up and down a bit.', 'My youngest bounced on that toadstool until supper. We’d to bring supper to her, in four goes.'], passed: ['You can’t have missed the toadstool, {way}. If somebody was above it at the time, that’ll have been my youngest.'], tip: ['There’s a toadstool, {way}, that you can bounce on. I sat down on it to rest, and I could see the sea.', 'If you’ve sore feet, there’s a toadstool, {way}. You sit on it, and then you’re above it, and then you sit on it.'] },
  { seen: ['You tickled that nose, didn’t you? It rained leaves here for an hour, and then somebody said “bless me.”', 'You know that hill with the nose. My mother-in-law has a garden on the left cheek.'], passed: ['That hill you came past, {way}: it had a nose, didn’t it? I’ve said so for years, and they told me to lie down.'], tip: ['There’s a hill, {way}, with a nose. If you tickle it, do it from a side you don’t mind leaving by.', 'The hills are asleep about here, and one of them snores, {way}. I wouldn’t tickle the nose, but I’d like to watch you do it.'] },
  { seen: ['You pressed the button. We all felt it, and nobody can say what it was.', 'It says not to press it, and you pressed it, and I’m not cross. I’ve pressed it nineteen times.'], passed: ['You saw the button, {way}, and you didn’t press it. I couldn’t have done that, and I’ve a cousin who’s no longer allowed out that way.'], tip: ['There’s a big red button, {way}, with a sign that says not to. I’m only telling you where it is.', 'Don’t press the red button, {way}. That’s what it says, and that’s all that it says, and I think about it at night.'] },
  { seen: ['Did you plug the big stone in? I was on hold with it for a year once, and I’d got to second.', 'You’ve been to the Monolith, then. It asked me how I’d rate it, and the plug fell out.'], passed: ['You’ll have seen the black stone, {way}, and you’ll have wondered. It’s only unplugged, if that helps.'], tip: ['There’s a tall black stone, {way}, and its plug has come out. If you put it back, take something to read.', 'There’s a great black stone, {way}, and it’s out of order. Somebody’s kicked the plug out, and I’m not saying who, but it was me.'] },
  { seen: ['You wound up those little worlds. Mine’s the small one, and I’d thank you not to stop it on a Monday.', 'I like to go and watch them go round, those heavens. On one of them, it’s always lunch.'], passed: ['You came by the clockwork, {way}, with the worlds on it. The third one along is us, and I always feel I ought to stand up straight.'], tip: ['All the worlds are {way}, on brass arms, and you can wind them up. We’re on there, look for the one that says so.', 'You can see where we live, from outside, {way}: it’s all on brass arms, going round. Give it a wind if it’s slowed down.'] },
]
