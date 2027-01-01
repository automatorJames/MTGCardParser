// What people say, by what it is about (facts.ts says when, and fills the blanks). A line is for anybody, or for those of some
// trades, who prefer it. Two sentences are the most that go into a balloon. Nothing is said that facts.ts hasn't seen to be so:
// what is only made up is about the speaker, and never about the world.
//
// Whoever reads only this one line, on their first evening, must know who is spoken of, what is meant, and what they can do
// about it. So the plain thing comes first, by its name, and a joke is only ever something on the side.
//
// {way} is how far and which way, as in "a short walk north of here"; {foe} has its article, as in "the Craw Wurm".

export type Line = string | { by: string; say: string }
const by = (trades: string, ...lines: string[]): Line[] => lines.map(say => ({ by: trades, say }))

export const LINES = {
  // For the first days: how one gets on here, each from somebody else.

  tipDuel: [
    'Walk up to a creature on the road, and it will duel you. You each stake a card, drawn at random from your decks, and the winner keeps both.',
    'If you want more cards, duel the creatures on the road. The winner takes the card that the loser staked, so pick a creature you can beat.',
  ],
  tipLose: [
    'If you lose a duel, the creature that beat you keeps the card you staked. Find that same creature again, and you can win it back.',
    'Don’t worry too much about losing a duel. It costs you the one card you staked, and never the whole deck.',
  ],
  tipDeck: [
    'When you win a good card, put it into your deck and take a weak one out. A deck of forty is plenty, and about seventeen of those should be lands.',
    'Look through your deck after every few duels. Swapping one weak card for a better one is how everybody gets stronger.',
  ],
  tipShop: [
    'The card shop on our square buys cards as well as selling them. Sell what your deck doesn’t need, and buy what it does.',
    'Every town has a card shop, and each pays more for some cards than for others. Ask what sells there before you part with anything.',
  ],
  tipInn: [
    'You can sleep at {inn}, here in town, for five coins. Do it before dark, because robbers are out on the roads at night.',
    'If it’s getting late, take a bed at {inn}. It’s five coins, and you wake up in the morning with all your cards.',
  ],
  tipBoard: [
    'Look at the notice board on the square. The bounties on it pay coins, and a town you’ve helped is your friend: that gives you more life in duels on the road.',
    'If you need coins, try the notice board. Each bounty on it says what somebody needs done, and what they pay for it.',
  ],
  tipCourier: [
    'If you see a small golden creature running away from you, that’s a courier. Chase it and hit it, and it drops a card.',
    'Each of the golden couriers on the road carries a card. A courier is quick, but it trips now and then, and that’s when to catch it.',
  ],
  tipHall: [
    'At our card shop, four people at the tables will duel you once a day each. You each stake a card, and the winner keeps both.',
    'When you’ve got a deck you like, try it at the tables in our card shop. The people there each stake a card, the same as creatures on the road do.',
  ],
  tipSmith: [
    'If one of your cards gets creased, take it to a smith. The smith presses it flat again for a few coins, and it’s worth more afterwards.',
  ],
  tipGate: [
    'The guardians are the strongest players there are, and beating one is half of what it takes to bring out the next set. The nearest is {guardian}, at {place}, {way}.',
    'Beating a guardian brings the next set of cards much nearer. {guardian} is the closest one, at {place}, {way}, but build up your deck first.',
  ],

  // What the player has done.

  won: [
    'You’re the one who beat {foe} by {near}! News like that gets here before you do.',
    'I heard that you beat {foe}. I’d been walking the long way round to stay clear of it.',
    'Somebody saw you win your duel with {foe}, near {near}. Well played!',
    ...by('Hunter', 'I found your tracks by {near}, where you beat {foe}. That one had been bothering me all week.'),
    ...by('Watch', 'I had {foe} on my list of trouble by {near}. You’ve beaten it, so I’ve crossed it off, and thank you.'),
    ...by('Youngster', 'You beat {foe}! When we play duels now, I’m always you.'),
    ...by('Minstrel', 'I’m writing a song about you and {foe}. So far I’ve got the part where you win.'),
    ...by('Healer', 'You beat {foe}, I hear. Good, that’s one less thing out there sending me patients.'),
  ],
  wonCard: [
    'Is it true that you won a {card} from {foe}? I hope it’s in your deck by now.',
    'You beat {foe} and got a {card} for it! That’s a good day’s work.',
    ...by('Card Trader,Shopkeeper', 'So you won a {card} off {foe}. Play it if it suits your deck, and if it doesn’t, sell it.'),
    ...by('Smith', 'You won a {card} from {foe}, I hear. If it’s creased, a smith can press it flat for you.'),
  ],
  wonGrown: [
    '{teller} in {from} says that you beat {foe} with your eyes shut. Is that true, or is it just how {teller} tells it?',
    'We heard about you and {foe} from {teller}, over in {from}. In that story you won on the very first turn.',
    '{teller} in {from} told me about your duel with {foe}. There were two of them in the story, and you beat both.',
  ],
  wonTall: [
    'The story from {from} is that {foe} was as big as a windmill when you beat it. I think {teller} has added a bit.',
    '{teller} in {from} says you beat nine of {foe} at once, on a burning bridge. It was only the one, wasn’t it?',
    'Everybody’s telling the story of you and {foe} now, and it grows every time. {teller} in {from} has you riding a dragon.',
  ],
  streak: [
    'You’ve won {n} duels in a row! Whatever is in that deck, don’t change it now.',
    'That’s {n} wins one after another, I hear. You could try something harder: a dungeon, or a guardian.',
    ...by('Elder', 'You’ve won {n} in a row, I’m told. I did that once, and then I got careless, so watch out.'),
  ],
  lost: [
    'I heard that you lost to {foe}. It happens to everybody, and you can always go back and beat it.',
    'So {foe} beat you. Maybe try something smaller first, and come back to it with a better deck.',
    ...by('Healer', 'You lost a duel to {foe}, I hear. Have a rest and something to eat, and then look at your deck.'),
    ...by('Elder', 'So {foe} beat you. I’ve lost more duels than you’ve played, and I learned more from those than from the others.'),
    ...by('Youngster', 'I heard {foe} beat you! I still think you’re the better player.'),
  ],
  lostCard: [
    'I’m sorry that you lost your {card} to {foe}. If you find that creature again and beat it, you can win the card back.',
    'So {foe} has your {card} now. It will still have it when you’re ready to play it again.',
    ...by('Card Trader,Shopkeeper', 'You lost a {card} to {foe}, I hear. If you can’t win it back, a card shop may have another.'),
  ],
  slump: [
    'You’ve lost {n} duels in a row, I hear. Try adding a land or two to your deck, as most people play too few.',
    'That’s {n} losses running, isn’t it? Go for smaller creatures for a while, and build your deck up again.',
    ...by('Baker,Innkeeper', 'You’ve lost {n} in a row? Sit down, eat something, and have a good look at your deck.'),
  ],
  guardianFell: [
    'You beat {guardian}, and now {place} is open! I’ve waited {years} years to see what’s on the other side.',
    'Thank you for beating {guardian}. My whole family walked through {place} yesterday, just because we could.',
    'Is it true that you beat {guardian}? Then anybody can go through {place} now, and we can visit the next land.',
    'Everybody’s talking about how you beat {guardian} at {place}. My children all want to be duelists now.',
    'You did it, {guardian} is beaten! There’s a queue of people at {place}, all wanting to see the other side.',
    'I didn’t think anybody would ever beat {guardian}. I lost a bet over it, and I’m still happy.',
    'With {guardian} beaten, the road through {place} is free. If you haven’t been through yet, go and look around.',
    ...by('Card Trader,Shopkeeper', 'Since you beat {guardian}, all my customers ask me what was in your deck. I wish I knew!'),
    ...by('Baker,Innkeeper', 'You beat {guardian}! There are travelers coming through {place} again, and all of them are hungry, so business is good.'),
    ...by('Traveler', 'I’d been stuck on this side of {place} for years. Now you’ve beaten {guardian}, I can finally get on.'),
    ...by('Watch', '{guardian} has stood down, and {place} is open. That’s good work, and it’s one gate less for me to worry about.'),
    ...by('Minstrel', 'Every inn wants to hear the song of how you beat {guardian}. I’d better finish writing it.'),
  ],
  lordFell: [
    'You beat {guardian} in {place}! Nobody around here had ever managed that.',
    'People say you walked into {place} and beat {guardian} at home. I’d have been too scared to knock.',
    ...by('Elder', 'I never thought I’d live to see {guardian} beaten. I’ve been telling people for years that it couldn’t be done.'),
    ...by('Youngster', 'You beat {guardian}! Is {place} really as big inside as everybody says?'),
  ],
  lodgerFell: [
    'I hear you beat {guardian} in {place}, who cheats like nobody else. What was in that trove?',
    'Somebody saw {guardian} walk out of {place} with a suitcase. That was you, wasn’t it?',
    ...by('Elder', '{guardian} had lodged in {place} since I was small, and never lost once. How did you do it?'),
    ...by('Innkeeper', '{guardian} stayed here on the way from {place}, and told me all about losing to you. All night.'),
  ],
  setOut: [
    'There are new cards in the shops: {set} is out, and people say it’s because of all you’ve done. Have you opened a pack yet?',
    '{set} has come out, thanks to you! My cousin has bought six packs already.',
    ...by('Card Trader,Shopkeeper', '{set} is out, and I’ve hardly sat down since. Come in and look, it’s all new cards.'),
    ...by('Elder', 'So the new cards are called {set}. In my day there was only the one set, and we knew every card in it.'),
  ],
  // What each thinks of the latest set is in sets.ts.
  setSoon: [
    'People say {set} is about to come out. Everybody’s been so excited about cards lately, and that’s your doing.',
    'Have you heard? {set} can’t be long now. I’m putting a few coins aside for the first packs.',
    ...by('Card Trader,Shopkeeper', 'The next set, {set}, is nearly here. A bit more excitement about cards around here, and they’ll send us the first packs.'),
    ...by('Youngster', '{set} is coming! {set} is coming! I’ve been saving up for it since spring!'),
    ...by('Elder', 'They tell me {set} comes next. I’ve only just learned the names of the cards we have.'),
  ],
  setFades: [
    'There are fewer creatures from {set} on the roads now that {newer} is out. A few always stay, but you’ll have to look harder for them.',
    'If you still need cards from {set}, watch for its creatures. Each week there are fewer of them, and more from {newer}.',
    ...by('Hunter', 'I used to see creatures from {set} on every road. These days most of the tracks are from the {newer} ones.'),
  ],
  setDone: [
    'I hear you have nearly four of every card in {set}. That must be why so few of its creatures bother you anymore.',
    'Four of every card in {set}, or close to it! I didn’t think anybody could collect that many.',
  ],
  setRoams: [
    'New creatures have turned up since {set} came out. I saw {creature}, {way}, and I’d never seen one before.',
    'There’s {creature} about, {way}. It’s one of the new ones out of {set}, so it may have a card you don’t.',
    ...by('Hunter', 'If you want cards from {set}, go for the new creatures. There’s {creature}, {way}.'),
    ...by('Youngster', 'I saw {creature}, {way}! It’s from {set}! I’ve got the card of it!'),
  ],
  dungeonDone: [
    'You went into {place} and beat {boss}! We’d all been afraid of that place.',
    'I heard that you got to the bottom of {place} and won against {boss}. Was there really treasure?',
    ...by('Elder', 'You beat {boss}, down in {place}. People have been going in there since I was young, and coming out again very quickly.'),
  ],
  castleFell: [
    'You beat {boss} in {place}! Nobody thought that the lord of that castle could lose.',
    'So {place} has lost its lord, now that you’ve beaten {boss}. Another color may well try to take it.',
  ],
  savedHere: [
    'You got rid of {foe} at our gate! {town} won’t forget it, and you have a friend in us from now on.',
    'Thank you for sending {foe} away. We couldn’t get in or out until you came.',
    ...by('Baker', 'Since you beat {foe} for us, I’ve named a bun after you. It’s my best seller.'),
    ...by('Watch', 'I should have dealt with {foe} myself, and I’m very glad I didn’t have to. {town} owes you one.'),
    ...by('Youngster', 'I saw you beat {foe}! I was watching from behind the cart!'),
  ],
  savedThere: [
    'You’re the one who saved {town} from {foe}. I’ve got friends there, so thank you.',
    'Word came from {town} that you beat {foe} at their gate. If ever we’re in trouble, I hope that you’re near.',
    ...by('Traveler', 'I’ve just come through {town}. They’re all telling how you chased {foe} away from the gate.'),
  ],
  failed: [
    '{town} hoped that you’d come and beat {foe}, but nobody came. In the end they paid it to go away.',
    'Did you hear about {town}? {foe} stayed at the gate until they paid it to leave.',
  ],
  courier: [
    'You caught one of the golden couriers! I’ve chased them for years and never got near.',
    ...by('Hunter', 'You caught a courier by {near}, I hear. The trick is to wait until it trips, isn’t it?'),
    ...by('Youngster', 'You caught a golden courier! What card did it have?'),
  ],
  robberBeat: [
    'You fought off {robber} in the dark! {robber} had robbed half this town.',
    'I heard that {robber} tried to rob you, and lost. We’re all sleeping better for it.',
    ...by('Watch', 'You beat {robber}? I’ve been after that robber all year. Good work.'),
  ],
  robbed: [
    'I heard that {robber} robbed you on the road at night. Stay in town after dark, or hit any robber who comes close.',
    ...by('Watch', 'So {robber} got away with something of yours. If it was a card, look for it on the shelf at an inn, or at the Night Market: that’s where stolen cards end up.'),
    ...by('Innkeeper', '{robber} robbed you, did they? That’s why I tell everybody to take a bed before dark.'),
  ],
  carried: [
    'You had a bad night out on the road, I heard, and they had to carry you to {town}. It’s safer to sleep at an inn.',
    ...by('Healer', 'They carried you into {town} the other night, didn’t they? Robbers only come out in the dark, so travel by day.'),
  ],
  fell: [
    'I heard that you took a fall by {near}. Look before you jump out there, as the ground isn’t always where you’d like it.',
    ...by('Youngster', 'I heard you fell down by {near}! Did it hurt?'),
  ],
  sneezed: [
    'You woke the dragon in {place}, and she sneezed you out! Next time, walk only while she’s snoring.',
    'I could see the smoke from here when that dragon in {place} sneezed at you. When the snoring stops, stand still.',
  ],
  sung: [
    'You played the tune back to the stones at {place}, and now they sing in the evenings. I’d never heard them before.',
    ...by('Minstrel', 'You got the stones at {place} to sing! I’ve been trying to do that for years.'),
  ],
  found: [
    'Somebody told me that you found a {card} in {place}. I must have walked right past it.',
    'You found a {card}, just lying in {place}! I’ll be looking more carefully from now on.',
  ],
  draftWon: [
    'You won the draft in {town}! Building a winning deck out of cards you’ve just been handed isn’t easy.',
    ...by('Card Trader,Shopkeeper', 'I hear you won the {set} draft in {town}. There’s a poster for ours by my door.'),
  ],
  draftLost: [
    'You played in the {set} draft in {town}, I hear. It didn’t go your way, but there’ll be another.',
  ],
  cupWon: [
    'You won the tournament in {town}! Three matches against people who practice, and with a deck of your own.',
    'They say nobody at the tournament in {town} could beat your {deck}. I’d like to see it played some day.',
    ...by('Card Trader,Shopkeeper', 'Since you won in {town}, everybody asks me whether I have the cards for your {deck}.'),
  ],
  cupLost: [
    'I heard that you played in the tournament in {town}. Those people practice every evening. I wouldn’t dare.',
    'Next time you play in {town}, try to bring a sideboard. That’s what my neighbor says, and my neighbor has won one of those.',
  ],
  sold: [
    '{keeper} in {town} told everybody about the {card} that you sold there. You got {n} coins for it, didn’t you?',
    'I saw a {card} for sale in {town}. {keeper} says it used to be yours.',
  ],
  bought: [
    'You paid {n} coins for a {card}, over in {town}? It must be a very good card.',
    '{keeper} in {town} says you bought a {card} there. I hope that it’s winning you some duels.',
  ],
  hallWon: [
    'You beat {foe} at the card shop in {town}, I hear. {foe} will want to play you again.',
  ],
  hallLost: [
    '{foe} is telling everybody about beating you at the card shop in {town}. Go back tomorrow and win.',
  ],
  bounty: [
    'You took care of a bounty in {town}, “{bounty}.” People there were very pleased about it.',
    'Aren’t you the one who took care of “{bounty}” in {town}? We could use somebody like you here, so look at our board too.',
  ],

  // What goes on.

  threatHere: [
    'Please help us: {foe} is standing at our gate and won’t leave. We’ve {days} left before we have to pay it to go.',
    '{foe} is blocking our gate. If you beat it in a duel, the whole town will be grateful.',
    'Did you see {foe} at the gate? Somebody has to duel it within {days}, and none of us is good enough.',
    ...by('Watch', '{foe} is at the gate, and it beat me in a duel. We’ve {days} left, so could you try?'),
    ...by('Youngster', 'There’s {foe} at the gate, and nobody will let me fight it! Will you?'),
    ...by('Elder', '{foe} is at our gate, and we can’t hold out longer than {days}. Beat it, and you’ll always have friends here.'),
  ],
  threatThere: [
    '{town} needs help! {foe} is at their gate, {way}, and they can only hold out for {days}.',
    'If you want to help somebody, go to {town}, {way}. {foe} is blocking their gate, and somebody has to beat it within {days}.',
    ...by('Traveler', 'I couldn’t get into {town}, because {foe} is standing at the gate. They’ve {days} left, if you’d like to help.'),
  ],
  oursNow: [
    '{by} has taken over {place}, where we live. You’ll meet other creatures on the roads around here now.',
    'All of {place} belongs to {by} now. There’s a new flag up, and there are new creatures about.',
  ],
  taken: [
    'Have you heard? {by} has taken {place}, so there’ll be different creatures there now.',
    'There’s a new flag on {castle}, as {place} belongs to {by} these days.',
    ...by('Traveler', 'I came through {place}, and it’s changed hands. {by} holds it now.'),
  ],
  muster: [
    '{by} is getting ready to attack {place}. If somebody beat {n} of their creatures there, they’d give up.',
    ...by('Watch', '{by}’s creatures are gathering round {place}. Beat {n} more of them, and the attack is off.'),
  ],
  quiet: [
    'You’ve beaten so many creatures in {place} that there’s hardly one left. Somebody else will move in before long.',
    ...by('Hunter', 'There’s nothing left to hunt in {place}, you’ve beaten them all. Something new will come in a day or two.'),
  ],
  guests: [
    'Be careful in {place}. It was empty, so {by} has sent stronger creatures in there.',
    ...by('Hunter', 'The creatures in {place} aren’t the usual ones. {by} moved in, and those are a good deal stronger.'),
  ],
  shaken: [
    'With its lord beaten, {castle} has nobody to defend it. Another color will have taken {place} by morning.',
  ],
  marketSoon: [
    'The Night Market is on tonight, {way}. It opens after dark, and it sells things that no card shop has.',
    'If you’re still up after dark, go to the Night Market, {way}. No robber comes near its lanterns.',
    ...by('Card Trader,Shopkeeper', 'The Night Market is on tonight, {way}. You can find good cards there, but look closely, because some of them are fakes.'),
    ...by('Youngster', 'The Night Market is on tonight, {way}! I’m not allowed to go! Tell me what it’s like!'),
  ],
  marketWas: [
    'Did you go to the Night Market by {town} last night? It’s gone again by day, and the next one will be somewhere else.',
  ],
  learned: [
    'Watch out for {creature}, {way}, the one with a rosette. The rosette means that it has a newer and better deck.',
    ...by('Marshal,Elder', 'If a creature wears a rosette, it has learned some new cards. There’s {creature} like that, {way}.'),
  ],
  prowls: [
    'If you’re looking for a duel, there’s {creature}, {way}. I kept well clear of it myself.',
    'I saw {creature} on the road, {way}. Is your deck good enough for that?',
    'Be careful if you go out, there’s {creature} about, {way}.',
    ...by('Hunter', 'I’ve been following {creature}, {way}. It’s a strong one, so check your deck before you walk up to it.'),
    ...by('Farmer', '{creature} keeps walking through my field, {way}. I’d be glad if somebody beat it.'),
    ...by('Watch', 'There’s {creature} out there, {way}. I’m only a watchman, but a duelist might like the look of it.'),
    ...by('Traveler', 'I met {creature} on the road, {way}. I don’t play cards, so I ran.'),
  ],
  shinyOut: [
    'There’s a creature about that glitters all over. Whoever beats it wins its card, as good as new.',
    ...by('Hunter', 'I saw {creature} that shines like a new coin. Those are rare, and if you beat one you get its card, without a scratch on it.'),
  ],
  gateShut: [
    '{place} is shut, {way}, and {guardian} guards it. You have to beat {guardian} in a duel to get through.',
    'The only way through {place} is to beat {guardian}. It’s {way}, if you think your deck is ready.',
    ...by('Traveler', 'I wanted to go through {place}, {way}, but {guardian} beat me in a duel. I’ll need a better deck.'),
    ...by('Marshal', '{guardian} guards {place}, {way}. Bring a deck that can win a long duel, not only a quick one.'),
  ],
  lordSits: [
    '{guardian} sits at the far end of {place}, {way}. It’s a huge keep, and you have one life for all the duels in it.',
    '{place} is {way}. Do it in one go: if you leave before you’ve beaten {guardian}, only the chests you opened stay open.',
    ...by('Marshal', 'In {place}, {way}, there’s a fountain right before {guardian}. Save it until you really need it.'),
    ...by('Elder', 'I got as far as {guardian} once, in {place}, {way}. I had two life left. It was a short duel.'),
  ],
  lodgerThere: [
    '{guardian} isn’t the only one in {place}, {way}. {name} lodges there too, off the way, and has a trove of rare cards.',
    'They say {name} cheats even worse than {guardian}. Both of them live in {place}, {way}, and they don’t speak.',
    ...by('Traveler', 'I got lost in {place}, {way}, and ran into {name}. I lost my duel, but I saw the trove behind them.'),
    ...by('Watch', 'If you beat {name} in {place}, {way}, they’re gone for good and their trove is yours. Nobody has yet.'),
  ],

  // Odd things that stand about.

  dungeonThere: [
    'There’s a dungeon called {place}, {way}. There are treasure chests inside, and somebody strong at the very end.',
    'Have you been down {place}, {way}? Life that you lose in one duel in there stays lost in the next, so go in with a good deck.',
    ...by('Watch', 'We keep people away from {place}, {way}, unless they can play. There’s treasure in it, but it’s a lot of duels in a row.'),
  ],
  crypt: ['There’s a crypt called {place}, {way}, full of bells. Listen to the tune that’s played to you, and then ring it back on the bells.', ...by('Minstrel', 'In {place}, {way}, you have to repeat a tune on the bells to get on. I got it on my third try.')],
  library: ['There’s a sunken library called {place}, {way}. Turn the wheels in it to move the water up and down, and you’ll find the way through.', ...by('Fisher', 'If you go into {place}, {way}, look for the wheels. They change how high the water stands, and that opens new ways.')],
  catacomb: ['If you go into {place}, {way}, follow the little flame. It shows you where the floor is safe, so don’t run ahead of it.', 'It’s very dark in {place}, {way}. There’s a small flame that walks in front of you, and it knows where the holes are.'],
  foundry: ['There’s an old foundry called {place}, {way}, and its machines are still running. Watch the floor, and don’t stand where it starts to glow.', ...by('Smith', 'I used to work in {place}, {way}. When the floor begins to glow, get off it.')],
  cellar: ['The doors in {place}, {way}, are asleep. Some open if you knock, some while they yawn, and some only if you stand quite still.', ...by('Farmer', 'In {place}, {way}, listen to what the doors mumble. It tells you how to get them to open.')],
  archive: ['In {place}, {way}, whole rooms move about on rails. Get in one, pull the handle, and it takes you somewhere else.', ...by('Elder', 'I got lost in {place}, {way}. The rooms in there move when you pull a handle.')],
  den: ['There’s a dragon asleep in {place}, {way}, on a heap of treasure. Walk while she snores, and stand still when the snoring stops.', ...by('Youngster', 'There’s a real DRAGON in {place}, {way}! I got as far as the door! She’s asleep, so you have to go on tiptoe!')],
  hiveShut: ['There’s a hill, {way}, that hums, and it’s sealed shut. Nobody knows what’s inside, but it’ll open one day.'],
  hiveOpen: ['The humming hill has opened, {way}, and it’s full of slivers. What one sliver in there can do, all of them can do.'],
  ringGuarded: ['There’s a ring of old stones, {place}, {way}, and a creature guards it. If you beat that creature, go and stand in the middle, and listen.', ...by('Minstrel', 'The stones at {place}, {way}, can sing, but not while there’s a creature guarding them. Beat it, and then listen.')],
  ringAwake: ['Go and stand in the ring of stones at {place}, {way}. They sing you a tune, and if you hit them in the same order, they give you something.', ...by('Minstrel', 'Five of the stones at {place}, {way}, can sing. Hit them in the order they sang, and don’t hurry.')],
  ringSung: ['You can hear the stones at {place} from here some evenings. They’re still singing the tune that you played to them.'],
  scarecrow: [
    'There’s a talking scarecrow by the road, {way}, called {name}. He asks riddles, and he pays you if you get one right.',
    'Do you like riddles? {name} the scarecrow has plenty of them, {way}, and there are coins in it if you’re clever.',
    ...by('Farmer', 'I put a scarecrow by the road, {way}, and he started talking. His name is {name}, and he likes riddles better than crows.'),
    ...by('Youngster', '{name} the scarecrow asks really hard riddles! He’s {way}!'),
  ],
  roadCat: [
    'There’s a cat called {cat} by the road, {way}. It’s friendly, so do stop and pet it.',
    ...by('Youngster', 'There’s a cat called {cat}, {way}! If you pet it enough, it walks along with you!'),
  ],
  roadCatMet: ['I hear you’ve made friends with {cat}, the cat out on the road. It’s always pleased when somebody stops.'],
  townCat: [
    'That cat on the square is called {cat}. Everybody here feeds it, and it lets each of us think we’re the only one.',
    'Have you met {cat}, our town cat? You can pet it, if it holds still.',
    ...by('Fisher', '{cat}, our town cat, waits for me every evening. I know it’s only because of the fish.'),
  ],
  otherCat: ['They have a very nice cat in {town}, called {cat}. If you go there, give it a scratch behind the ears.'],
  jetty: [
    ...by('Fisher', 'There’s a jetty, {way}, where you can fish. Pull only when the float goes right under, not when it wobbles.'),
    'You can go fishing at the jetty, {way}. It’s mostly fish and old boots, but now and then somebody pulls up a card.',
  ],
  gallery: [
    'There’s a gallery here in town. Try jumping into one of the paintings: you can really go inside.',
    'Have you been in our gallery yet? One of my neighbors jumped at a painting, and landed in it.',
  ],
  galleryThere: ['There’s a gallery in {town}, {way}, where you can jump right into the paintings. I’d go again tomorrow.'],
  well: ['Our well answers questions. Give it a coin, ask it anything, and it answers with the name of a card.', ...by('Youngster', 'The well TALKS! You give it a coin and ask it something, and it says a card!')],
  outfitter: [
    'There’s an outfitter on the square who sells equipment. You can only wear two things at a time, so choose well.',
    'Have you been to the outfitter’s cart yet? It’s never the same four things for long.',
    ...by('Smith', 'The outfitter buys old equipment too, if you’ve something that you don’t wear. You get half of what it cost.'),
    ...by('Watch', 'Whatever you’re wearing, it’s no use to you at the tables in the card shop. There it’s only cards.'),
  ],
  gearWorn: [
    'I like your {gear}! Is that from the outfitter, or is there a story to it?',
    'My aunt used to wear exactly the same as you: {gear}. She never lost a duel. She never played one either.',
    'I see that you’re wearing something new. {gear}, isn’t it? I’d be afraid of breaking it.',
    ...by('Smith', 'Let me see your {gear}. Good work, that. Not mine, but good.'),
    ...by('Youngster', 'Can I try your {gear}? I almost never drop things!'),
  ],
  gearFine: [
    '{gear}! I thought that was only in stories. I’d keep that under your coat if I were you.',
    'Somebody told me that you were walking about with your own {gear}. I called it nonsense, and now I have to apologize.',
    'How does one come by something like your {gear}? No, don’t tell me. I’d only go and try it.',
    ...by('Smith', 'Nobody knows how to make another {gear}. If it breaks, please don’t bring it to me.'),
    ...by('Youngster', 'Mom says that I’m not to ask for your {gear}. So I’m only asking where you got it!'),
  ],
  chest: ['There’s a chest with a card in it in one of the houses here. People don’t lock their doors, and you’re welcome to look.', ...by('Watch', 'One of the houses here has a chest with a card in it, and it’s for whoever finds it. So no, it isn’t stealing.')],
  lying: ['You’re looking for {thing}, aren’t you? I saw something like it, {way}.', ...by('Hunter', 'I passed something lying in the grass, {way}. It could be {thing}, the one that you’re after.')],

  // Other people, elsewhere.

  colleague: [
    'If you’re ever in {town}, {way}, say hello to {name}. We’re both in the same trade: {name} is the {trade} there.',
    '{name}, the {trade} in {town}, does the same work as I do. We write to each other, and mostly we complain.',
    'People say that {name} in {town} is an even better {trade} than I am. I’ve heard that {name} says so too.',
  ],
  keeperThere: [
    'There’s another card shop in {town}, {way}, called {shop}. {keeper} has other cards than you’ll find here, and other prices.',
    'Before you sell a good card here, ask {keeper} in {town} as well. The shop there is called {shop}, and it may pay you more.',
  ],
  hostThere: [
    'If you’re in {town} when it gets dark, sleep at {inn}. {keeper} runs it, and the soup is good.',
    'I always stay at {inn} when I’m in {town}, {way}. {keeper} knows everybody who comes through.',
  ],
  smithThere: ['{keeper}, the smith in {town}, pressed the crease out of my best card. You’d never know that it had been bent.'],
  elderThere: ['If you want to know about the guardians, ask {keeper} in {town}. Nobody knows more about the old days.'],
  marshalThere: ['{keeper} is the marshal at the card shop in {town}, {way}. The players there have other decks than ours.'],
  collector: ['{name} in {town} collects {what}. If you have some that you don’t need, {name} will swap you a card for a few of them.'],
  tradesShop: ['{name} is at {shop} with a binder today, and wants to trade cards. Offer some that you don’t play.', 'If you want to trade cards, look for {name} at {shop}. It has to be today.'],
  tradesHall: ['{name} is at the tables in our card shop today, and wants to trade cards. Take some that you don’t play.'],
  neighbor: [
    '{name}, over there, has lived here longer than I have. Have you two talked yet?',
    'Have you talked to {name}, the {trade}? {name} always hears the news before I do.',
  ],
  mate: [
    '{name} and I play cards here every evening. I’m losing at the moment, so come back later.',
    'That’s {name}, over there. We’ve been friends since we were small, and we still can’t agree on anything.',
  ],
  ownShopHere: ['Your card shop, {shop}, is doing this town good. I bought something there only yesterday.', ...by('Card Trader,Shopkeeper', 'So {shop} is yours. I’ve been round to look at your prices, and I’m a little worried.')],
  ownShopThere: ['Aren’t you the owner of {shop}, over in {town}? My neighbor goes there for cards.'],
  wish: ['I saw a {card} in the card shop in {town}. Isn’t that the one that you’ve been wishing for?'],
  pet: [
    'What a lovely companion! It’s like {foe}, only small, and you call it {pet}, don’t you?',
    'So that’s {pet}! I didn’t know that anybody could keep {foe} as a pet.',
    ...by('Youngster', 'Can I pet {pet}? I’ve read all about them!'),
    ...by('Hunter', 'I’ve hunted {foe} all my life, and you’ve got a tame one called {pet}. Now I feel bad about it.'),
  ],
  mat: ['Somebody told me about your playmat, “{mat}.” I’d like to have one like that myself.'],
  seenTowns: ['You’ve been to {n} towns by now, I’m told. I’ve lived here all my life and I’ve seen two.', ...by('Traveler', 'You’ve been to {n} towns already? You’re nearly as bad as I am.')],
  bedtime: ['It’ll be dark soon, and that’s when the robbers come out. {inn} has beds for five coins.', ...by('Watch', 'Get indoors before dark, if you can. The robbers who come out at night don’t play for your cards, they just take them.')],
  linked: ['Everybody in {town} is on your side since you helped us. That’s why you begin your duels on the road with more life.'],

  // What they are to each other (who.ts). ask is said by either end to begin with, and sends word to the other; carried is said by
  // whoever gets that word, and back by the one who sent it. {kin} and {gran} are what the other is to the speaker, {craft} is what was learned.

  kinAsk: [
    'My {kin} {name} lives in {town}, {way}. We had a silly quarrel about {about}, so if you go there, please say hello from me.',
    'If you get to {town}, would you look in on my {kin} {name}? We argued about {about} {years} years ago, and I’d like to make up.',
  ],
  kinCarried: [
    'You’ve met my {kin} {name} in {town}? After that quarrel about {about}, I’m glad to get a hello, so please say hello back.',
    'A hello from {name}, my own {kin}! Tell {them} that I’m sorry about {about}, and that I’d love a visit.',
  ],
  kinBack: [
    'You found my {kin} {name}, and I’m forgiven about {about}? Thank you, I’ll go to {town} and visit.',
    'So {name} says hello back! I’ve been worrying about that quarrel over {about} for {years} years, and it took you one trip.',
  ],
  grandAAsk: [
    'My grandchild {name} lives in {town}, {way}, and loves {about}. If you go there, say that I’m coming for the holidays.',
  ],
  grandACarried: ['You’ve met my grandchild {name} in {town}? Thank you for bringing me the news, and tell {them} that I’m coming to visit.'],
  grandABack: ['So you told {name} that I’m coming! Now I’d better start packing, as {town} is a long way at my age.'],
  grandBAsk: [
    'My {gran} {name} lives in {town}, and taught me all about {about}! If you go there, will you say hello from me?',
  ],
  grandBCarried: ['My {gran} {name} sent you, all the way from {town}? Is it about the holidays? I can’t wait!'],
  grandBBack: ['You said hello to my {gran} {name}! Thank you! Was there cake?'],
  gameAsk: [
    'I’ve played {name}, the {trade} in {town}, at {about} for {years} years. If you go there, say that I want a rematch.',
    '{name} in {town} still thinks that nobody can win against {them} at {about}. Tell {them} I’m ready to try again.',
  ],
  gameCarried: [
    '{name} in {town} wants a rematch at {about}? Tell {them} that I’ve been practicing, and that I accept.',
    'So {name} sent you about our games of {about}. Say yes from me, and say that I’m going to win.',
  ],
  gameBack: [
    '{name} said yes to a rematch at {about}? Then I need to start practicing today.',
  ],
  recipeAsk: [
    'People here like my {about}, but {name} in {town} is said to be a better cook. Could you ask {them} for the recipe?',
  ],
  recipeCarried: [
    '{name} sent you about the recipe for my {about}? It’s no secret: say that I put in a pinch of nutmeg.',
  ],
  recipeBack: ['So the secret of the {about} that {name} makes is nutmeg! I’d never have guessed, thank you.'],
  partnersAsk: [
    '{name} and I once had {about} together, {years} years ago. {name} lives in {town} now, so if you go there, say that I miss those days.',
  ],
  partnersCarried: [
    '{name} told you that we once had {about} together? Those were good times, and tell {them} I’d do it all again.',
  ],
  partnersBack: ['{name} would do it all again? Then maybe we should: {about}, and this time we’ll plan it properly.'],
  debtAAsk: [
    '{name} in {town} borrowed {about} from me {years} years ago, and I’d like that back. If you’re over there, could you mention it?',
  ],
  debtACarried: ['So {name} in {town} remembers borrowing {about} from me. Tell {them} that there’s no hurry, but it has been {years} years.'],
  debtABack: ['You talked to {name} about {about}, and I’ll get it back? Thank you, that’s more than I’ve managed in {years} years.'],
  debtBAsk: [
    'I borrowed {about} from {name} in {town} {years} years ago, and I still haven’t paid {them} back. If you go there, say that I haven’t forgotten.',
  ],
  debtBCarried: [
    '{name} in {town} sent you about {about}, didn’t {name}? It’s true that I still owe that, so say I’ll bring it soon.',
  ],
  debtBBack: ['You told {name} that I haven’t forgotten {about}, and there’s no hurry? What a relief.'],
  apprenticeAAsk: [
    'I taught {name} {craft} for {years} years, and {name} left because of {about}. If you’re ever in {town}, say there’s always a place here.',
  ],
  apprenticeACarried: ['You’ve met {name}, who used to learn {craft} from me? Say that I’m proud of {them}, whatever happened about {about}.'],
  apprenticeABack: ['{name} was pleased to hear from me? I’m so glad, as we didn’t part well, over {about}.'],
  apprenticeBAsk: [
    'I learned {craft} from {name}, in {town}, but I left over {about}. If you go there, please say thank you from me.',
  ],
  apprenticeBCarried: ['There’s still a place for me with {name} in {town}? I left over {about}, so that’s very kind, and please say thank you.'],
  apprenticeBBack: ['You thanked {name} for me, and {name} is proud of me? I’ve wanted to hear that for {years} years.'],
  letterAAsk: [
    'I wrote a letter to {name} in {town}, about {about}, and I never got an answer. If you go there, could you ask whether it came?',
  ],
  letterACarried: ['So {name} did get my letter about {about}, and didn’t know what to answer? Say that any answer will do.'],
  letterABack: ['My letter did reach {name}, then, and there’s an answer coming? Thank you, I’d nearly given up.'],
  letterBAsk: [
    'I got a letter from {name} in {town} about {about}, and I never answered it. If you go there, say that I’m sorry, and that I’ll write.',
  ],
  letterBCarried: ['{name} asked about the letter? It did come, and I’m ashamed that I never answered, so please say that I’ll write this week.'],
  letterBBack: ['{name} isn’t cross with me about the letter? Then I’ll sit down and answer it tonight.'],
  far: [
    '{rel} lives in {town}, on the other side of {gate}. I can’t visit until somebody beats {guardian}, who guards it.',
    'I haven’t seen {rel} since {gate} was closed. If you ever beat {guardian} and get to {town}, please say hello from me.',
  ],
  reunited: [
    'Because you beat {guardian}, {gate} is open, and I can visit {rel} in {town} again! Thank you.',
    'I’ve had a letter from {rel} in {town}, the first since {gate} was closed. That’s thanks to you.',
  ],
  metKin: [
    'You’ve met {rel} in {town}, haven’t you? I got a letter, and you were in it.',
    '{rel} wrote to me from {town} and said that you’d stopped to talk. That was kind of you.',
  ],

  // Those who keep something, among whatever else they talk about.

  inn: [
    'A room is five coins, and that includes a bowl of soup. If you can’t pay, you can sleep in the hay for nothing.',
    'You sleep until morning here, and by then the shops have new cards in. It’s a good way to spend a night.',
  ],
  chapel: ['I light a candle for everybody who’s stuck without enough lands. We go through a lot of candles.', 'You’re welcome to sit here for a while. Most people who come in have just lost a duel.'],
  study: ['There are guardians at the gates between the lands, and one in each keep. Every time one of them loses, the next set of cards comes a good deal nearer.', 'I have a globe here with six lands on it. You can only get from one land to the next by beating whoever guards the gate.'],
  hall: ['Ask anybody at these tables for a duel. You each stake a card, drawn at random from your decks, and the winner keeps both.', 'If you’d like to play without risking your own cards, try a draft. The poster in the shop tells you when.'],
  nextGoal: [
    'Your next big duel is with {guardian}, at {place}, {way}. Win some smaller ones first, and put the best cards you win into your deck.',
    'Beat {guardian}, at {place}, {way}, and a whole new set of cards comes out. Go when your deck wins more often than it loses.',
  ],
  smithy: ['If you have a creased card, I can press it flat again. It costs a few coins, and the card is worth more afterwards.', 'At the other end of my bench you can make fakes of cards. Some shops look very closely, so be careful where you sell one.'],
} satisfies Record<string, readonly Line[]>

export type Topic = keyof typeof LINES

/** The eighteen sights, by their number (toys/sights.ts): what is said to someone who has tried it, to someone who has only gone by, and to someone who hasn't seen it, who is told the way. */
export const SIGHT_LINES: readonly { seen: string[]; passed: string[]; tip: string[] }[] = [
  { seen: ['You’ve been to the giant chess board, haven’t you? White has nine pawns on it, and there should only be eight.'], passed: ['You must have seen the giant chess board, {way}. Go up to it next time, as anybody can make a move.'], tip: ['There’s a giant chess board, {way}, with pieces taller than you are. Go and make a move, everybody does.'] },
  { seen: ['You’ve been to the giant feather! Did you try jumping afterwards? You go much higher.'], passed: ['You’ll have seen that giant feather, {way}. If you take a bit of it, you can jump much higher for a while.'], tip: ['There’s an angel’s feather as tall as a barn, {way}. Take a bit of it, and you can jump much higher for a while.'] },
  { seen: ['You pushed that big sundial, didn’t you? It suddenly got late here, and my cake burned.'], passed: ['You’ll have seen the big sundial, {way}. If you push its hand, the day really does go faster.'], tip: ['There’s a big sundial, {way}. If you push its hand, it gets later all at once, so mind when you do it.'] },
  { seen: ['You’ve seen the ship in the giant bottle, haven’t you? I always feel sorry for the tiny crew.'], passed: ['You’ll have seen the giant bottle, {way}. Look closely next time: there’s a ship in it, with a tiny crew.'], tip: ['There’s a giant bottle, {way}, with a ship in it, and a real crew the size of your thumb. Tap on the glass and they shout.'] },
  { seen: ['You’ve met the turtle that carries the lighthouse! It’s hundreds of years old, and it’s still walking.'], passed: ['Did you see what that lighthouse stands on, {way}? It’s a giant turtle.'], tip: ['There’s a lighthouse, {way}, and it’s built on the back of a giant turtle. It moves, but very slowly.'] },
  { seen: ['You’ve been to the wave that never breaks! I went right up and touched it, and it was solid.'], passed: ['You’ll have seen that huge wave, {way}. It never breaks, so you can walk right up and touch it.'], tip: ['There’s a huge wave, {way}, that has been standing still for years. It never breaks, so you can walk right up to it.'] },
  { seen: ['You’ve talked to the giant skull, I hear. It has better manners than most people in this town.'], passed: ['You’ll have seen the giant skull, {way}. Say good evening to it next time, and it answers.'], tip: ['There’s a giant skull, {way}, and it can talk. Say good evening to it, as it’s very polite.'] },
  { seen: ['You tried to blow out the giant candle, didn’t you? Everybody does, and it always comes back on.'], passed: ['You’ll have seen the giant candle, {way}. Try blowing it out next time, nobody has managed it yet.'], tip: ['There’s a candle as big as a house, {way}. Nobody has ever managed to blow it out, but you could try.'] },
  { seen: ['Was that you, playing the bone organ? We could hear it all the way here, and it was rather good.'], passed: ['That pile of bones you went past, {way}, is an organ. You can play on it, and it sounds lovely.'], tip: ['There’s an organ made of bones, {way}, and anybody may play it. It sounds much nicer than it looks.'] },
  { seen: ['You’ve been up in the goblin’s rocket! I saw it go, and I was glad to see you walking about afterwards.'], passed: ['You’ll have seen the goblin rocket, {way}. If you light the fuse, you go with it.'], tip: ['There’s a goblin with a rocket, {way}. If you light the fuse, it carries you a little way and drops you.'] },
  { seen: ['You knocked on the dragon’s egg, didn’t you? It always knocks back once more than you did.'], passed: ['You’ll have seen the dragon’s egg, {way}. Knock on it next time, because it knocks back.'], tip: ['There’s a dragon’s egg, {way}, as big as a cart, and it’s still warm. If you knock on it, something knocks back.'] },
  { seen: ['You’ve been to the great balancing rock, haven’t you? I pushed it as well, and it still didn’t fall.'], passed: ['You’ll have seen the great balancing rock, {way}. It looks as if it’s about to fall, but it never does.'], tip: ['There’s a huge rock, {way}, that looks as if it’s about to fall. You can push it with one finger, and it only wobbles.'] },
  { seen: ['You’ve been on the big swing, haven’t you? I saw somebody fly right over the trees.'], passed: ['You’ll have seen the swing on the big old tree, {way}. Have a go, but hold on, as it throws you a long way.'], tip: ['There’s a swing on a big old tree, {way}. It throws you off at the top, and that’s the best part.'] },
  { seen: ['You’ve been bouncing on the giant toadstool! My youngest won’t come home from there either.'], passed: ['You’ll have seen the giant toadstool, {way}. Climb on top next time, because you can bounce on it.'], tip: ['There’s a giant toadstool, {way}. If you climb on top you can bounce as high as a house.'] },
  { seen: ['You tickled the sleeping hill’s nose, didn’t you? We heard the sneeze from here.'], passed: ['Did you notice that one of the hills has a nose, {way}? If you tickle it three times, it sneezes.'], tip: ['One of the hills is asleep, {way}, and you can see its nose. Tickle it a few times and it sneezes.'] },
  { seen: ['You pressed the big red button, didn’t you? So did I, and I still don’t know what it does.'], passed: ['You’ll have seen the big red button, {way}, with the sign that says not to press it. Didn’t you want to?'], tip: ['There’s a big red button, {way}, with a sign that says not to press it. Everybody presses it.'] },
  { seen: ['You’ve plugged in the black stone, haven’t you? It thanked me for waiting, and then the plug fell out.'], passed: ['You’ll have seen the tall black stone, {way}. Its plug has come out, and if you put it back in, it talks.'], tip: ['There’s a tall black stone, {way}, with a plug lying beside it. If you plug it in, it starts to talk.'] },
  { seen: ['You wound up the clockwork planets! They’d nearly stopped, so thank you.'], passed: ['You’ll have seen the clockwork planets, {way}. They’re slowing down, but anybody may wind them up.'], tip: ['There’s a big clockwork, {way}, that shows all the planets going round. Anybody may wind it up.'] },
]
