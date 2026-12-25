// What bounties with a cause say: why somebody wants something done, by what has come about in the world. causes.ts puts in who, where and when.
// Somebody who reads only the notice, on their first evening, has to know who asks, what they want done, where, and why. So each says it outright,
// with one small joke at most, and names whoever it speaks of before it says "they" or "it".
// {name} is the hunted one, {one} what it is with an article and {kind} without; {town} is where the notice hangs and {next} a town not far off;
// {kin} is somebody of the giver's in {kintown}, and {friend} only their name; {thing} is what was lost. {day}, {place}, {patch}, {by}, {from}, {set} and the rest are as they sound.

export interface HuntWords { notices: readonly string[]; titles: readonly string[]; greet: readonly string[]; beaten: readonly string[]; thanks: readonly string[] }

export const HUNT_WORDS = {
  set: {
    notices: [
      'Since {set} came out on {day}, there’s {one} on the road to {next}. It’s the first that anybody in {town} has seen, and it stops everyone who goes by for a duel. It calls itself {name}. Please beat it, so that we can use our road again.',
      'A new creature has come to the road to {next}, out of {set}, the set from {day}. It’s {one}, and it goes by {name}. Nobody in {town} has played against one before. Would you go first? I’ll watch, from behind something.',
      'I went to {next} for eggs and met {name}, {one}, out of the new set, {set}. It beat me in five turns. I’d never seen its cards before. You play better than I do, so please go and beat it for me.',
    ],
    titles: ['the Newcomer', 'First of Its Kind', 'New in These Parts'],
    greet: ['I’m new here. Is this where one plays?', 'You’ve never played against one like me, have you?', 'I only came out this week. Be gentle.'],
    beaten: ['Beaten already! And I’m still new.', 'So that’s how they play around here.', 'I’ll have to learn your cards, too.'],
    thanks: ['So it can be beaten! I’ve told everyone in {town}, and how you did it.', 'Thank you! I’ve been to {next} and back, and I met nobody but a goat.'],
  },
  lost: {
    notices: [
      'I heard that {one} beat you {place} on {day}. There’s another one on the road to {next} now, called {name}, and it stops all of us. You know by now how they play. Would you try again, with this one?',
      'You lost to {one} {place} on {day}, I hear. So did I, to one called {name}, on the road to {next}. I’m no good at cards, but you are. If you beat it, we’ll both feel better.',
      '{kin} in {kintown} wrote that {one} beat you {place} on {day}. We have the same trouble: {name}, another {kind}, sits by our road to {next}. Please beat this one. I’ll write to {kintown} about it at once.',
    ],
    titles: ['Another of Them', 'the Next One', 'Who Has Heard of You'],
    greet: ['You lost to {one}, didn’t you? I’m one too.', 'I’ve heard about you. You lost.', 'Back for more? Good.'],
    beaten: ['You’ve been practicing!', 'That’s not how I heard it goes.', 'All right. Now we’re even.'],
    thanks: ['You did it! Nobody can say now that you can’t beat {one}.', 'That’s the road clear, and you’ve got your own back. Well done.'],
  },
  beat: {
    notices: [
      'You beat {one} {place} on {day}. I’m sorry to say that its ghost is on the road to {next} now. It’s called {name}, and it wants a rematch. Please play it once more, so that it can rest, and I can sleep.',
      'Do you remember the {kind} you beat {place} on {day}? Its ghost has turned up on the road to {next}. It answers to {name}, and asks everybody where you are. Please beat it again. I’ve told it that you’d come.',
    ],
    titles: ['Who Wants a Rematch', 'the Ghost', 'Back Again'],
    greet: ['There you are! I want a rematch.', 'You beat me once. I haven’t stopped thinking about it.', 'I’m a ghost now. It’s your fault, but I’m not cross.'],
    beaten: ['Beaten twice. Fine. Now I can rest.', 'All right. You really are better.', 'Thank you. That was bothering me.'],
    thanks: ['The ghost is gone! It said goodbye to me very politely.', 'I slept all night. Thank you. No ghost, no questions.'],
  },
  guests: {
    notices: [
      '{patch} was empty, because so many creatures there had been beaten. So {by} has sent bigger ones to live in it. The biggest is {name}, {one}. I used to go walking there. Please beat it, so that I can go back.',
      'Hardly anything lived in {patch} any more, and now {by} has filled it with big creatures. {name} is the worst of them: {one}, as tall as our bell tower. Please go there and beat it, before it finds the way to {town}.',
    ],
    titles: ['of the Large Size', 'the Biggest', 'Tall as a Tower'],
    greet: ['Speak up! You’re a long way down.', 'I was told that this place was empty.', 'You’re small. Can you reach the table?'],
    beaten: ['I’ll sit down for a bit. Mind your feet.', 'Beaten by somebody that size!', 'I should have stayed at home. It has higher ceilings.'],
    thanks: ['We felt it fall from here! Thank you. I went for a long walk there this morning.', 'We can go for walks there again. Everybody in {town} is grateful.'],
  },
  muster: {
    notices: [
      '{by} is gathering in {patch}, and means to take more land. {name} leads them there. It’s {one}. If you beat it, the others won’t know what to do, and {town} may be left in peace.',
      'I counted eleven campfires in {patch} last night. They belong to {by}, which wants the land round here. The one who gives the orders is {name}, {one}. Please go there and beat it.',
    ],
    titles: ['the Captain', 'Who Gives the Orders', 'Who Leads Them'],
    greet: ['I lead this army. Who are you?', 'You won’t stop us. We’ve got a plan.', 'I’ve an army behind me. You’ve got a deck.'],
    beaten: ['Tell them to start without me.', 'We’ll have to change the plan.', 'Fall back! That’s an order.'],
    thanks: ['There are fewer campfires tonight. I counted them twice. Thank you.', 'They don’t know who leads them now. They’re arguing about it. We can hear it from here.'],
  },
  taken: {
    notices: [
      '{by} took {patch} from {from} on {day}. {name} was left there to guard it. It’s {one}, and it lets nobody from {town} through. I pick berries there. Please go and beat it.',
      'Since {day}, {patch} belongs to {by}, and {name} is in charge there. It’s {one}, and it blows a horn at five every morning. We hear it in {town}. Please beat it, so that we can sleep.',
    ],
    titles: ['the New Guard', 'Who Was Left in Charge', 'Early Riser'],
    greet: ['Halt! This land is ours now.', 'I’m in charge here. I’ve got a horn.', 'Nobody from {town} gets through.'],
    beaten: ['Then somebody else can be in charge.', 'I’ll have to report this.', 'The land’s still ours. It’s only me who lost.'],
    thanks: ['I slept until seven! Thank you.', 'I’ve been berry picking again. Nobody stopped me. I’ve kept you some jam.'],
  },
  gate: {
    notices: [
      'You beat {guardian} on {day}, and {gate} has been open since. That’s good for trade, but creatures from {land} come through it now as well. {name} was the first: {one}, close by the gate. Please beat it.',
      'Now that {guardian} is beaten, anybody can come through {gate}. On {day}, {name} did. It’s {one}, from {land}, and it stops everyone who wants to go across. Would you deal with it? You did open the gate.',
    ],
    titles: ['from the Other Side', 'the First One Through', 'a Long Way from Home'],
    greet: ['The gate was open, so I came through.', 'I’m not from here. I play all the same.', 'Are you the one who opened the gate? Thank you!'],
    beaten: ['I’m going back home.', 'You play well on this side.', 'Fine. I only came to look.'],
    thanks: ['It went back through the gate, and shut nothing behind it. Still, thank you!', 'One can go across again. My first cart left this morning.'],
  },
  about: {
    notices: [
      'There’s {one} on the road to {next}, called {name}. It stops everyone who goes by and plays them for a card. I go by twice a day, and I’m running out of cards. Please beat it.',
      '{kin} wanted to come from {kintown} for supper, and turned back, because {one} sits by our road. It’s called {name}. Please beat it, so that {friend} can visit. The soup is still on the stove.',
      'I take my cart to {next} every week, and {name} always stops me on the way. It’s {one}, it wants a duel, and I always lose. Please beat it for me, so that I get there with something left to sell.',
      'In {next} they say that {name} is our problem, and here in {town} we say that it’s theirs. It’s {one}, it sits by the road between us, and it has beaten both our elders at cards. Please settle it. Beat it, and we’ll share the thanks.',
      '{kin} in {kintown} writes to me every week, but no letter has come for three weeks. {name} takes the letters. It’s {one}, on the road to {next}. Please beat it, and I’ll get my mail again.',
      '{name} has told everyone that the road to {next} costs a coin. It doesn’t. {name} is {one}, and it made that up. I’ve paid it four times. Please beat it, so that it goes away.',
      'The children of {town} aren’t allowed out to play, because there’s {one} on the road to {next}. It goes by {name}. Please beat it. They’ve been indoors for a week, and they’ve started on the drums.',
    ],
    titles: ['of the {next} Road', 'Who Stops Everybody', 'the Regular'],
    greet: ['Stop! Nobody gets by without a duel.', 'You’re from {town}, aren’t you? They always lose.', 'This is my road. Let’s play for it.'],
    beaten: ['All right. The road’s yours.', 'I’ll go and find another road, then.', 'You’re the first from {town} to beat me.'],
    thanks: ['I walked to {next} and back this morning, and nobody stopped me. Thank you!', 'The road’s clear! I’ve sent word to {next}. They’ll be as glad as we are.'],
  },
  giant: {
    notices: ['There’s {one} on the road to {next}, and it’s far bigger than they ought to be. It’s called {name}. Carts can’t get round it, and nobody in {town} dares to play it. Please go and beat it, so that it moves.'],
    titles: ['Far Too Big', 'Who Fills the Road'],
    greet: ['I can’t hear you from up here. Let’s just play.', 'Go round me? You can try.'],
    beaten: ['All right, I’ll move. Stand back.', 'You’re very good for somebody so small.'],
    thanks: ['It moved! The first carts have gone through to {next}. Thank you.', 'The road’s open. There’s a big dent in it, but one can drive round that.'],
  },
  tiny: {
    notices: ['Please don’t laugh. There’s {one} on the road to {next}, no bigger than a loaf of bread, and it has beaten everybody in {town} at cards. It’s called {name}. Please go and beat it. We’d all feel a little taller.'],
    titles: ['Size of a Loaf', 'Small but Good'],
    greet: ['Down here! Yes, me. Let’s play.', 'I’ve beaten bigger ones than you. They’re all bigger.'],
    beaten: ['Please tell them that I was taller.', 'You’re the first one to beat me!'],
    thanks: ['You beat it! We’re all very relieved, and a little ashamed.', 'It’s gone, and it took a very small suitcase. Thank you!'],
  },
  gold: {
    notices: ['There’s {one} on the road to {next}, and it’s gold all over. It’s called {name}. The sun shines on it so brightly that three carts have driven into the ditch. Please beat it, and ask it to stand in the shade.'],
    titles: ['Gold All Over', 'Who Shines'],
    greet: ['Yes, I’m gold. Shall we play?', 'Don’t look straight at me. Look at your cards.'],
    beaten: ['You’ve scratched me!', 'All right. I’ll stand in the shade.'],
    thanks: ['It stands in the shade now. The carts are out of the ditch. Thank you!', 'I can see the road to {next} again. It has always had a bend in it, it turns out.'],
  },
  // What the first thing led to.
  afterFetch: {
    notices: [
      'You brought me back {thing}, and I’m still grateful. But now {one} on the road to {next} says that it saw it first, and wants to have it. It’s called {name}. Please beat it, so that I can keep what’s mine.',
    ],
    titles: ['Who Says It’s Theirs', 'Finders Keepers'],
    greet: ['You took what I’d found! I want it back.', 'If I win, I get what you found. Agreed?'],
    beaten: ['All right. It was never mine.', 'I only wanted it because somebody else had it.'],
    thanks: ['Then it’s mine, and nobody says otherwise. Thank you, for both times!', 'It has given up. I’ve locked mine away all the same, just to be sure.'],
  },
  afterCollect: {
    notices: [
      'I put the cards you brought me in my window, and now {name} wants them. It’s {one}, from the road to {next}, and it says it will play me for them. I can’t play. I only like the pictures. Please beat it for me.',
    ],
    titles: ['Who Wants the Cards', 'the Collector'],
    greet: ['Are you the one who brought those cards? I want them.', 'I saw some nice cards in a window. I mean to win them.'],
    beaten: ['Then I’ll just look at them through the window.', 'They’re safe from me now. They’re nice cards, though.'],
    thanks: ['My cards are safe! They’re still in the window, so come and look whenever you like.', 'Thank you! It still comes by to look at them, but it says good evening now.'],
  },
} as const satisfies Record<string, HuntWords>
export type HuntCause = keyof typeof HUNT_WORDS

/** Why a thing lies where it lies; what it is to be without it (Thing.miss) is said after. */
export const FETCH_WORDS = {
  // By who was about in the night, if there is something of their own to say.
  robbers: {
    underwoods: 'The robber Mr. Underwood stopped you on {day} night, I hear. He’d been at my house before that, and took {thing}. Somebody saw him drop it by the road to {next}. Please look for it there.',
    hush: 'The robber you met on {day} night, the Late Mr. Hush, is a ghost, and he’d been in my kitchen before. He took {thing}, but ghosts can’t carry things for long. It must lie by the road to {next}. Please bring it back.',
    dennis: 'You met Dennis on {day} night, the robber who looks like a signpost. I’d asked him the way an hour before, and he took {thing}. He has no hands, so he’ll have dropped it by the road to {next}. Please go and look.',
    fingers: 'Slow Fingers robbed me on {day} night, just before he met you. He took {thing} and went off toward {next}. He’s old, and it’s heavy for him, so he’ll have left it by the road. Please bring it back.',
    lapel: 'The robber you met on {day} night, Dusty Lapel, had been in at my window first. It took {thing}, and dropped it by the road to {next} when it saw a lantern. Moths do that. Please go and look for it.',
    dimity: 'You met the robber from under Mrs. Dimity’s bed on {day} night. It had robbed me first, and it hid {thing} under that bed. It must have fallen out by the road to {next}. Please look for it there.',
    otherMoon: 'There were two moons on {day} night, and one of them was a robber. You met it. It had taken {thing} from me before that, and I saw something fall by the road to {next}. Please go and look for it.',
    crumpet: 'Captain Crumpet, the robber you met on {day} night, had robbed me an hour before. He took {thing}. He’s very small, so he can’t have carried it far along the road to {next}. Please bring it back.',
    overdue: 'Madam Overdue robbed me on {day} night, before she met you. She said that {thing} was a library book, and took it. I think she saw her mistake, and left it by the road to {next}. Please go and look.',
    wick: 'Little Wick, the robber you met on {day} night, is a candle flame. It had snatched {thing} from me just before. That was too heavy for it, so it must lie by the road to {next}. Please bring it back.',
  } as Record<string, string>,
  robber: ['The robber you met on {day} night, {robber}, had robbed me an hour before, and took {thing}. It’s worth nothing to a robber, so I think it was thrown away by the road to {next}. Please look for it there.'],
  taken: [
    'I was having a picnic in {patch} on {day}, when {by} came and took the place from {from}. I ran, and I left {thing} lying there. I don’t dare to go back. Would you fetch it?',
    'I used to go to {patch} for walks. On {day}, {by} took it from {from}, and I was chased out. I left {thing} behind. Please bring it back to me. You don’t frighten as easily.',
  ],
  guests: ['I left {thing} in {patch}. It was quiet there then. Now {by} has sent big creatures to live in it, and I can’t go back alone. Would you go there and fetch it for me?'],
  quiet: ['Hardly any creatures live in {patch} now, so I thought it was safe to go for a walk there. Then I heard a noise, and ran, and dropped {thing}. The noise was a sheep. Please go and look for it. I’m too embarrassed.'],
  lost: ['I met {one} on the road to {next}, like the one that beat you {place} on {day}. I ran, and I dropped {thing}. It must lie near the road. I don’t want to meet that creature again. Would you go and look?'],
  dungeon: [
    'I went into {dungeon} to get out of the rain, and got lost. I found the way out again in the end, but I left {thing} down there. I’m not going back in. Would you?',
    '{kin} in {kintown} told me that {dungeon} was empty. It isn’t. Something down there chased me out, and I dropped {thing}. Please go down and get it. I’ve already written to {kintown}.',
    'My friends dared me to go down into {dungeon}, and I did. I came out a lot faster than I went in, and I left {thing} at the bottom. Please bring it back up.',
  ],
  shrine: [
    'I stopped to rest at {shrine}, and I put {thing} down beside me. I was almost home before I noticed that I’d left it there. It’s a long walk for me. Would you go and get it?',
  ],
  house: [
    '{kin} in {kintown} borrowed {thing} last spring and has forgotten to bring it back. It’s in a cottage there, and {friend} says to come and take it. I can’t get away from {town}. Would you go?',
    'I visited {kin} in {kintown}, and stayed the night in a cottage there. I left {thing} behind. If you’re going that way, would you fetch it? {friend} knows about it.',
  ],
  way: [
    'I dropped {thing} somewhere along the road from {next} to {town}. I’d go and look for it myself, but there’s {one} out there, and I can’t play cards. Would you go?',
    'I sat down to eat by the road to {next}, and {one} came along and wanted a duel. I ran, and left {thing} behind. Please go and get it for me. You can have the sandwich, if it’s still there.',
  ],
  courier: [
    'I gave {thing} to a courier, to take to {kin} in {kintown}. That was a week ago. The courier is lost, and just runs up and down between {town} and {next}. Please catch them and bring it back to me.',
    'A courier picked up {thing} from my doorstep by mistake, and now runs to {next} and back with it. I’ve shouted, but they never stop. You’re faster than I am. Please catch them.',
  ],
  // After a hunt.
  after: [
    'When you beat {hunted}, it ran off and left a heap of stolen things by the road to {next}. My neighbor saw it. I’ve been missing {thing} for weeks, so it must be there. Would you go and look?',
  ],
  afterCollect: [
    'I took the cards you brought me to {kintown}, to show them to {kin}. We had a lovely evening in a cottage there, and I left {thing} behind. Would you go and fetch it? The cards came home safely.',
  ],
} as const

/** How something came to be left at each of the landmarks (toys/sights.ts, in that order), as {who} might have. */
export const SIGHT_WORDS: readonly string[] = [
  'There’s a big chessboard out there that people call {sight}. I sat before it all afternoon and tried to find the right move. I didn’t, and I left {thing} lying beside it. Would you bring it back?',
  'I went to look at {sight}. It’s as big as a tree, and I looked up at it for so long that I forgot {thing} on the ground. Would you go and fetch it?',
  'I went to see {sight}. If you lean on it, it’s suddenly another time of day. It was night at once, so I ran home, and I left {thing} there. Would you fetch it for me?',
  'I tapped on the glass of {sight}, and somebody inside tapped back. I got a fright and ran, and I left {thing} there. Please go and get it. They seemed friendly, looking back.',
  'I went to see {sight}. The turtle is alive! It moved while I was leaning on it. I ran home, and I left {thing} lying next to it. Would you fetch it for me?',
  'I went to look at {sight}, the big wave that never breaks. I stood under it until I lost my nerve, and I left {thing} there. Would you go and get it? It really doesn’t break.',
  'I said good evening to {sight}, for fun, and it answered! I ran all the way home, and I left {thing} there. Please go and get it. You can talk to it. It was very polite.',
  'I tried to blow out {sight}. I blew until I was dizzy, and went home without {thing}. Would you go there and fetch it for me?',
  'I played a tune on {sight}, and something under the ground hummed along. I ran home, and I left {thing} there on the grass. Would you go and fetch it?',
  'I was looking at {sight} when somebody lit the fuse. I ran for my life, and I left {thing} there. Would you go and fetch it? Don’t light the fuse.',
  'I knocked on {sight}, and something inside knocked back. I walked away very quickly, and I left {thing} lying there. Would you fetch it, before whatever it is comes out?',
  'I gave {sight} a push, with one finger, and it creaked. I ran, and I left {thing} lying right beside it. It hasn’t fallen so far. Would you go and get it for me?',
  'I had a go on {sight}. It goes very high, and I dropped {thing} to hold on with both hands. I had my eyes shut, so I didn’t see where it fell. It must be close by. Would you look for it?',
  'I bounced on {sight}. On the ninth bounce {thing} fell out of my bag. It must lie close by, but I was told at home not to go there again. Would you go and look for it?',
  'I sat down to eat on a little hill, and it was {sight}. It sneezed, and I ran. I left {thing} there. Would you go and fetch it? Don’t tickle it.',
  'I went to look at {sight}. The sign says not to press it. I only put {thing} on it for a moment, and it clicked. I ran. Nothing has happened yet. Would you go and get it?',
  'I plugged in {sight}, to see what it does. It told me to wait, and played music. I waited an hour, went home, and left {thing} there. Would you go and fetch it?',
  'I wound up {sight}, and watched the planets go round until it was dark. It was beautiful, and I walked home without {thing}. Would you go there and bring it back?',
]

export interface Asks { name: string; notice: string; thanks: string }
export const COLLECT_WORDS = {
  set: [
    { name: 'One of the First', notice: '{set} came out on {day}. {kin} in {kintown} has some of the cards already, and writes to me about them every day. I’d like some too. Please bring me any three cards from {set}.', thanks: 'Three of them! I’ll write to {kintown} this very evening.' },
    { name: 'A First Look', notice: 'The new set, {set}, came out on {day}, and I haven’t seen one card of it yet. Neither has anybody else in {town}. Please bring me any three cards from it. I’ll show them to everyone.', thanks: 'So that’s what they look like! Everybody in {town} wants to see them. There’s a line.' },
  ],
  lost: [
    { name: 'What Beat Us Both', notice: 'I lost to {one} on the road to {next}, like you did {place} on {day}. I think it was because of a card they play, {card}. Please bring me {count} of those. I’d like to try them myself.', thanks: 'Thank you! Now I can see how it works. No wonder that we lost.' },
  ],
  about: [
    { name: 'If You Can’t Beat Them', notice: 'There’s {one} on the road to {next}, and it always beats me with the same card, {card}. I’d like to have that card in my own deck. Please bring me {count} of them.', thanks: 'Into my deck they go. Now let it stop me again!' },
  ],
  hall: [
    { name: 'From the Second Table', notice: '{player} plays in the Duelists’ Hall in {next}, and always wins with {card}. I play there on weekends, and I’d like to have that card too. Please bring me {count} of them.', thanks: 'Thank you! I’m off to the hall in {next}. {player} won’t be expecting this.' },
  ],
  taken: [
    { name: 'New Neighbors', notice: '{by} took {patch} on {day}, and that’s not far from {town}. I’d like to be on good terms with the new neighbors. Please bring me four different {color} cards to put in my window, to welcome them.', thanks: 'They look good in the window. I hope the new neighbors like them as much as I do.' },
  ],
  muster: [
    { name: 'Walls for {town}', notice: '{by} is gathering in {patch}, and that’s close to {town}. All we have is a fence. Please bring me four different Walls, for the decks of those who will defend the town.', thanks: 'Four good Walls! We feel safer already. We’re mending the fence all the same.' },
  ],
  threat: [
    { name: 'Help for {besieged}', notice: 'The town of {besieged} is in trouble. {foe} stands before its gate, and the people there have hardly any cards to fight with. Please bring me five creatures, any at all. I’ll see that they get them.', thanks: 'Thank you! I’ll send them to {besieged} tonight, and a pie with them.' },
  ],
  game: [
    { name: 'Raising the Stakes', notice: '{kin} in {kintown} and I have played {about} against each other for {years} years, for buttons. This time we want to play for cards. Please bring me six commons, any at all, so that I have something to lose.', thanks: 'That will do nicely. I do hope that I win. I usually don’t.' },
  ],
  kin: [
    { name: 'A Birthday Present', notice: 'It’s the birthday of {kin} in {kintown} soon, and {color} cards would be just the thing. Please bring me four different ones for a present. Last year I sent a turnip, and I’d like to do better.', thanks: 'Those are much better than a turnip! I’ll wrap them up tonight.' },
  ],
  owe: [
    { name: 'An Old Debt', notice: 'I’ve owed {kin} in {kintown} {about} for {years} years. We’ve agreed that I may pay in cards. Please bring me five creatures, any at all, and I’ll be out of debt at last.', thanks: 'That’s the debt paid! I can look {friend} in the eye again.' },
  ],
  recipe: [
    { name: 'The Recipe for {dish}', notice: '{kin} in {kintown} has the best recipe for {about}, and will trade it for three different instants. I don’t have any. Please bring me three, and I can cook it at last.', thanks: 'Now I’ll get the recipe! Come by for a plate when it’s done.' },
  ],
  visit: [
    { name: 'A Deck for the Road', notice: 'I want to go to {next}, and there’s {one} on the road that will want to play me. My deck is {color}, and it’s short of cards. Please bring me three different {color} cards.', thanks: 'That makes a whole deck! Now I dare to go to {next}.' },
    { name: 'As Good as {next}', notice: 'The card players in {next} have better cards than we have here in {town}, and they never stop saying so. Please bring me four different artifacts, so that we’ve something to show them.', thanks: 'Wonderful! I’ll invite the players from {next} this weekend, and show them these.' },
  ],
  // After a hunt.
  after: [
    { name: 'How You Did It', notice: 'Everybody in {town} is talking about how you beat {hunted}. I’d like to understand how its deck works. It played {card}, I hear. Please bring me {count} of those, so that I can try them.', thanks: 'So that’s how it played! And you beat it all the same. Well done.' },
  ],
} as const satisfies Record<string, readonly Asks[]>

/** What a giver says when next met, of the very thing one did for them: {what} is the hunted one's name, or the thing as they speak of it, or what the notice was called. */
export const THANKS = {
  hunt: ['Thank you again for beating {what}! Nobody has seen it since {day}.', 'I’ve told everybody in {town} that you beat {what}. They all want to know which deck you play.', 'Since you beat {what}, I sleep better. Thank you for that.'],
  fetch: ['Thank you again for finding {what}! I’ve shown it to everyone in {town}, and to some of them twice.', 'I still have {what}, thanks to you. I take better care of it now.', 'I was so glad to get back {what}. If you ever lose something yourself, ask me. I’ll help you look.'],
  collect: ['Thank you again for the cards you brought me on {day}! I look at them every evening.', 'I showed the neighbors the cards you brought me. Now they want some too.', 'The cards you brought me on {day} are just what I needed. Thank you.'],
}
/** And what somebody of theirs says of it, in another town: {giver} is how they call them, with {town}, where the notice hung. */
export const HEARD = {
  hunt: ['You beat {what}, didn’t you? {giver} in {town} wrote me three pages about it. Thank you for helping.', 'I had a letter from {giver} in {town}. It says that {what} is beaten, and that it was you who did it. Well done!'],
  fetch: ['{giver} in {town} wrote to me that you found {what}. That was kind of you. I’d promised to look for it, and I never did.', 'You’re the one who found {what} for {giver} in {town}! The whole family has had a letter about it.'],
  collect: ['{giver} in {town} wrote that you brought those cards. I’m going over to see them. I have to wash my hands first.', 'You’re the one who brought cards to {giver} in {town}! I got a long letter about each of them.'],
}
/** How somebody brings up in the street what they have hung on the board: {what} is as above, and how many of what for cards. */
export const OFFERS = {
  hunt: ['You play cards, don’t you? I’m looking for somebody to beat {what}. Here, this is what it’s about.', 'Could you help me? It’s about {what}. I’ve put up a notice, too. Here, read it.'],
  fetch: ['Could you help me? I’ve lost {what}, and I think I know where it is. Here, I’ve written it down.', 'You travel a lot, don’t you? Then perhaps you can bring back {what} for me. Here’s where it is.'],
  collect: ['You collect cards, don’t you? I’m looking for {what}. Here, this is what I need them for.', 'Could you help me? I need {what}, and I pay well. Here, I’ve written it down.'],
}
