// What bounties with a cause say: why somebody wants something done, by what has come about in the world. causes.ts puts in who, where and when.
// {name} is the hunted one, {one} what it is with an article and {kind} without; {town} is where the notice hangs and {next} a town not far off;
// {kin} is somebody of the giver's in {kintown}; {thing} is what was lost. {day}, {place}, {patch}, {by}, {from}, {set} and the rest are as they sound.

export interface HuntWords { notices: readonly string[]; titles: readonly string[]; greet: readonly string[]; beaten: readonly string[]; thanks: readonly string[] }

export const HUNT_WORDS = {
  set: {
    notices: [
      '{set} came out on {day}, and {name} came out with it. It’s the first {kind} anybody in {town} has seen. It’s been up and down the road to {next} ever since, showing itself to people. We’ve all seen it now.',
      'I opened a pack of {set} on {day}, and I thought, well, that’s only a picture. Then I looked out of the window. {name} is {one}, it’s on our road, and it has the same expression.',
      'Nobody in {town} knows what one does about {one}. They only came in with {set}, on {day}. The watch has looked it up, and the book stops just before. Would you go first? We’ll write it down.',
    ],
    titles: ['Fresh from the Pack', 'First of Its Kind', 'Still in Mint Condition'],
    greet: ['Is this the place? It looked bigger on the pack.', 'I’m new here. Be gentle. I shan’t be.', 'Mind the corners! I’m mint!'],
    beaten: ['Out for a week, and played already.', 'I’ve got a crease. I’ve actually got a crease.', 'Nobody told me that it goes both ways.'],
    thanks: ['So that’s how it’s done! The watch has written it all down, and drawn an arrow.', 'Then we know now. One down, and a whole set to go.'],
  },
  lost: {
    notices: [
      'We heard about {day}, {place}, and the {kind}. So has its cousin {name}, who’s come over to see whether everybody round here is as easy. I’d like it told that we aren’t. You’d put it best, I think.',
      'The {kind} that had the better of you {place} has been talking about it since {day}. Now {name}, its cousin, sits by our road and asks everyone whether they know you. I said I’d ask.',
      '{kin} in {kintown} heard how it went for you {place} on {day}. There’s no shame in it. But we’ve a second {kind} on our road now, called {name}, and it does an impression of you. It’s quite good.',
    ],
    titles: ['the Cousin', 'Who Has Heard of You', 'Next in Line'],
    greet: ['My cousin said you’d be easy. And taller.', 'Oh, it’s YOU! Do the face!', 'I’ve heard so much about you. All of it from one evening.'],
    beaten: ['My cousin left that part out.', 'You’ve been practicing. That’s cheating.', 'I shan’t tell the family. You mustn’t either.'],
    thanks: ['It’s gone home to the family. I’d like to hear how it puts it.', 'That’s us even, then! I say us. I held the notice up.'],
  },
  beat: {
    notices: [
      'You beat {one} {place} on {day}, and we were all very pleased. It hasn’t quite taken it in. {name} comes through my kitchen wall at night now, still holding seven cards, and asks whose turn it is.',
      'It’s about the {kind} you beat {place}. I don’t say that you did it wrong. But {name} is back, one can see the road through it, and it wants a rematch. Could you lose to it? No? Then the other thing.',
    ],
    titles: ['Who Would Like a Word', 'Still on Its Turn', 'Who Didn’t Notice'],
    greet: ['There you are. I never got to my end step.', 'I’ve been thinking about that block.', 'You look as if you’d seen a... oh. Right.'],
    beaten: ['Yes. All right. NOW I see it.', 'That’s twice. I can take a hint.', 'I’ll see myself out. Through the wall, thanks.'],
    thanks: ['It came by to say goodbye. By the front door! It opened it and everything.', 'It’s so quiet at night. Nobody asks whose turn it is. It’s nobody’s.'],
  },
  guests: {
    notices: [
      'You’ll know {patch}. It had been hunted quiet, and now {by} has moved the big ones in. {name} is the biggest. It’s {one}, and when it lies down of an evening, {town} gets dark early.',
      '{patch} stood empty, and I’d got used to it. Now {by} has sent {name}: {one}, of the large size. It has our scarecrows on its fingers, and does a play with them. It isn’t a kind play.',
    ],
    titles: ['of the Large Size', 'Who Blocks the Sun', 'the Second Helping'],
    greet: ['Speak up! You’re a long way down!', 'It was EMPTY. It said so on the gate.', 'Is that you shouting, or is it my knee?'],
    beaten: ['I’m going to sit. Mind out. MIND OUT.', 'I was told that nobody lived round here.', 'So this is what the ground is like. It’s nice.'],
    thanks: ['We felt the thump from here! There’s a pond now. The ducks are delighted.', 'We’ve got our evenings back. I’d forgotten about sunsets.'],
  },
  muster: {
    notices: [
      '{by} is gathering in {patch}, and it’s {name} that does the gathering. It’s {one}, with a list. Beat the one with the list, and I believe half of the rest will forget what they came for.',
      'There are campfires in {patch}, and all of them are {by}’s. {name} goes round from one to the next, and tells everybody how easy it’s going to be. It’s {one}. Would you go and be difficult?',
    ],
    titles: ['Who Has the List', 'Captain, for Now', 'Who Says When'],
    greet: ['You’re not on the list. Wait. How do you spell that?', 'Everyone behind me! ...Is there anyone behind me?', 'We march at dawn. Whose dawn, we’re still discussing.'],
    beaten: ['Tell them to start without me.', 'I’ve lost the list. I think I was on it.', 'Fall back! That’s an order. I’m doing it already.'],
    thanks: ['There’s one campfire less. I counted them twice, for the pleasure of it.', 'They’re all asking each other what the plan was. It’s lovely to hear.'],
  },
  taken: {
    notices: [
      '{patch} has been {by}’s since {day}, and {name} has been put in charge of saying so. It’s {one}, it says so at five in the morning, and sound carries. We’d heard. The whole of {town} has heard.',
      'When {by} took {patch} from {from} on {day}, {name} was left there to see that nobody takes it back. It’s {one}. It asked to see my papers. I was only picking berries. It has my berries.',
    ],
    titles: ['Under New Management', 'Who Was Left in Charge', 'Who Says So'],
    greet: ['Papers! No, not those. Proper ones.', 'This is ours now. I’ve a hat that says so.', 'State your business. If it’s berries, turn around.'],
    beaten: ['Then who’s in charge? Me? Still? Oh, no.', 'I’ll have to put this in the report.', 'It’s still ours. It’s only that I’m not.'],
    thanks: ['I slept until seven! In my own bed! With the window open!', 'Word is that they’re looking for somebody else to be in charge. Nobody’s in.'],
  },
  gate: {
    notices: [
      '{guardian} stood aside on {day}, and that was your doing, and we’re proud of you. Only, a gate is open from both sides. {name} has come through it from {land}. It’s {one}, it’s lost, and it’s cross with us about it.',
      '{gate} has been open since {day}, and the first one through it was {name}. We don’t often get {one} here. It doesn’t know our roads, so it has stopped in the middle of one, and waits to be told.',
    ],
    titles: ['from the Other Side', 'Who Took a Wrong Turn', 'the First One Through'],
    greet: ['Is this still my side? It doesn’t smell like my side.', 'You opened it. YOU explain it.', 'At home, everything here would be illegal.'],
    beaten: ['I’m going home. Which way did you say?', 'You people are very strict about roads.', 'Fine. I’d only come to look.'],
    thanks: ['It went back through, and wiped its feet on the way OUT. They’re different over there.', 'We’ve put up a sign now, for the next one. It says OTHER WAY.'],
  },
  about: {
    notices: [
      'There have always been a few of its sort on the road to {next}, and we nod to each other. {name} doesn’t nod. It’s {one}, it wants a card from everyone who goes by, and I go by twice a day.',
      '{kin} was coming over from {kintown} for supper, and sent word instead: there’s {one} sitting on our road, by the name of {name}, and it won’t move. The soup has gone cold twice. Please ask it to sit somewhere else.',
      'I’ve walked to {next} and back every week for years. Now {name} walks it with me. It’s {one}. It doesn’t bite. It talks about its deck, all the way there, and all the way back.',
      '{name} comes to our gate at night and tries the handle. It’s {one}, you’ll have seen them from the road. So far it hasn’t worked out that one pulls, but on the last few nights it’s been very close.',
      'In {next} they say that {name} is ours, and we say that it’s theirs. It’s {one}, it sits halfway, and it has beaten both of our mayors at cards. We’d like it settled. The mayors would like their hats.',
      'I was told that {one} only comes at you if you show fear, so I showed it a sandwich. {name} has waited for me on the road to {next} every day since, and I’m out of bread.',
      '{kin} in {kintown} writes to me every week, and I’ve had nothing for three. {name} has them. It’s {one}, it sits by the road and reads them out to the others. It does all the voices. Do stop it before the one about the wedding.',
      'Somebody told {name} that the road to {next} is a toll road. It’s {one}, so nobody has told it otherwise. I’ve paid it four times since I last had a coin. Twice, I wasn’t even going anywhere.',
      'The children of {town} play at being {name}. One of them is {one}, and the rest fall over. I’d like them to play at something else, and that won’t happen while it’s still out there on the road to {next}, winning.',
    ],
    titles: ['of the {next} Road', 'Who Was Here First', 'the Regular'],
    greet: ['Another one! Is there a line? There ought to be a line.', 'You’re from {town}, aren’t you? They always send somebody.', 'I was just about to go. I’ve been about to go since spring.'],
    beaten: ['All right, all right. The road’s yours. It’s mostly stones.', 'I’ll be off to {next}, then. They still think I’m good.', 'I’ll remember this. I’ll tell it differently, but I’ll remember it.'],
    thanks: ['I walked halfway to {next} and back this morning, just because one can.', 'Gone? Really gone? I’ll tell them in {next}. They owe me a hat.'],
  },
  giant: {
    notices: ['Between here and {next} there was a hill, and we put a bench on it. Now the hill has got up and turns out to be {name}. It’s {one}, much too much of it, and it still has our bench.'],
    titles: ['Formerly a Hill', 'Who Has Our Bench'],
    greet: ['Oh, good. I’d hoped that somebody would come up to my ankle.', 'Do sit. I seem to have a bench.'],
    beaten: ['That’ll hurt, when the news gets up here.', 'Mind out. I’m going to be a hill again.'],
    thanks: ['The bench is back! It’s a bit bent. So are we. It suits us better now.', 'It’s lain down again, a little further off. There’s a view!'],
  },
  tiny: {
    notices: ['Please don’t laugh. {name} is {one} the size of a loaf, and it has held the road to {next} against all of us since the weekend. Our baker went out and tried to pick it up. Our baker is feeling a little better now.'],
    titles: ['Not to Be Picked Up', 'the Abridged', 'Size of a Loaf'],
    greet: ['Down here. No, DOWN here. You’ll regret the bending.', 'I’ve beaten bigger than you. They’re all bigger. That’s the point.'],
    beaten: ['Tell them that I was taller.', 'I’d have won if you’d been standing in a hole.'],
    thanks: ['It bowed to me on its way out. I very nearly saw it.', 'The road’s open! We step very carefully, all the same.'],
  },
  gold: {
    notices: ['{name} is {one}, and gold right through. It stands on the road to {next} at noon, so that nobody can see where they’re going. Three carts are in the ditch, and all three drivers said how pretty it was.'],
    titles: ['Worth Every Penny', 'the Overdressed', 'Best Seen at Noon'],
    greet: ['Do squint. Everybody does.', 'Careful. You’re getting fingerprints on the view.'],
    beaten: ['You’ve scratched me. I was priceless, and now I’m used.', 'Don’t bite me. I know that you want to check.'],
    thanks: ['It has put on a coat! A brown one! We’re all so proud.', 'The carts are out of the ditch. One of the drivers has gone back for another look.'],
  },
  // What the first thing led to.
  afterFetch: {
    notices: [
      'You brought back {thing}, and I’ve been so happy. Now {name} has come to ask after it. It’s {one}, it sits by the road to {next}, and it says finders keepers. I’ve told it that you were the finder. It would like to discuss that.',
    ],
    titles: ['Who Says It Was Theirs', 'the Other Finder'],
    greet: ['So you’re the finder. I’m the keeper. Shall we?', 'I only want what’s mine. And what’s yours. It’s simpler.'],
    beaten: ['Finders keepers. Losers... I see. Yes.', 'I never liked it anyway. It was only that somebody else had it.'],
    thanks: ['It has asked whether it might visit now and then, just to look. I said on Sundays.', 'Then it’s mine, and nobody says otherwise! I’ve put a ribbon on it.'],
  },
  afterCollect: {
    notices: [
      'I put your cards in the window, as you’ll have seen. So has {name}. It’s {one}, it comes over from the road to {next} every evening and breathes on the glass, and now it wants to play me for them. I can’t play. I only like the pictures.',
    ],
    titles: ['Who Breathes on Glass', 'the Admirer'],
    greet: ['Are you the one with more of those?', 'I’m a collector. I collect from people.'],
    beaten: ['I’ll just look, then. Looking’s free. Is looking free?', 'Tell them to turn the third one a little to the left.'],
    thanks: ['The glass is clean! I’ve moved the third one a little to the left. I don’t know why. It looks better.', 'It left me a card of its own, face down. I haven’t dared to look.'],
  },
} as const satisfies Record<string, HuntWords>
export type HuntCause = keyof typeof HUNT_WORDS

/** Why a thing lies where it lies; what it is to be without it (Thing.miss) is said after. */
export const FETCH_WORDS = {
  // By who was about in the night, if there is something of their own to say.
  robbers: {
    underwoods: 'Mr. Underwood called on me on {day} night, just before he called on you. He asked about mortgages, in three voices, and when he’d gone, so had {thing}. He dropped it by the road to {next}. One of him never holds on.',
    hush: 'The Late Mr. Hush was in my kitchen on {day} night, before the two of you met. He bowed, and he left through the wall, and {thing} couldn’t follow him very far. It’ll be out by the road to {next}.',
    dennis: 'On {day} night I asked Dennis the way, as you did, I hear. He pointed left. I put {thing} down to look left, and when I looked back there was no signpost. He can’t hold much, with no hands. It’ll be by the road to {next}.',
    fingers: 'Slow Fingers robbed me on {day} night, over the space of about two hours. I heard that you were next. He set off for {next} with {thing}, and he’ll have had to put it down somewhere. It’s uphill.',
    lapel: 'Dusty Lapel came in at my window on {day} night, before you two met, and ate a cardigan. It took {thing} along for later, saw somebody’s lantern on the road to {next}, and forgot what it was holding.',
    dimity: 'What lives under Mrs. Dimity’s bed was out on {day} night, bed and all. You’ll remember it. It had been by here first, and {thing} went under the bed. Then it went over a bump, on the road to {next}.',
    otherMoon: 'There were two moons on {day} night. You’ll have seen, and I’m told you hit one. I’d only gone out to look, and one of them leaned down and took {thing}. It must have let go of it by the road to {next}.',
    crumpet: 'Captain Crumpet held me up on {day} night, as he did you. I laughed, and he took {thing} for that. It’s four times his size. He’ll have got it as far as the road to {next}, and not a step further.',
    overdue: 'Madam Overdue looked in on {day} night, before she got to you. She said that {thing} was sixty years late, and took it. I found a fine in its place. I think she left it by the road to {next}, to be collected.',
    wick: 'Little Wick was out on {day} night. You met, I hear. I’d held up {thing} to shade my eyes, and it was snatched right out of my hand, and it was hot, so it was dropped again. Somewhere by the road to {next}.',
  } as Record<string, string>,
  robber: ['{robber} was on the road on {day} night. You met, I hear. We’d met an hour before, and I came away without {thing}. It can’t have been worth much to a robber, so it’ll be lying by the road to {next}.'],
  taken: [
    'We were having a picnic in {patch} on {day}, when {by} came to take it. We left at a run. {thing} didn’t. It must be lying there still among all the new flags, if nobody has sat on it.',
    'I’d been to {patch} a hundred times. Then {by} took it from {from} on {day}, and I was asked to leave, by something with a spear. I didn’t like to say that I’d left {thing} behind.',
  ],
  guests: ['{patch} had gone so quiet that I took {thing} there for an afternoon. Then {by} moved the big ones in, and I came home by the short way, which is through the hedge. {thing} is still on the other side of it.'],
  quiet: ['It’s got so quiet in {patch} that I went for a walk there. It was TOO quiet. I heard a noise, and it was me, and I ran all the way home. {thing} isn’t with me. It’s with the quiet.'],
  lost: ['I met {one} on the way to {next}, the same sort that you ran into {place} on {day}. I hadn’t a card on me, so I threw {thing} at it. I missed. I’ve not been back to look, and you’d know what to do if it’s still there.'],
  dungeon: [
    'I only went into {dungeon} to get out of the rain. It goes down a good deal further than you’d think. I came out again past something with a deck, and {thing} is still down there, keeping my place.',
    '{kin} in {kintown} always said that there’s nothing in {dungeon} but the damp. Well, there is now. I went down to prove a point, and I came up without {thing}.',
    'They dared me to go to the bottom of {dungeon}, so I went. I put {thing} down to wave to everyone. Nobody was there, but for the one who lives there. It waved back. I left.',
  ],
  shrine: [
    'I put {thing} down by {shrine}, and walked round it three times for luck. I was halfway home before I noticed what I wasn’t carrying. I don’t know who got the luck.',
  ],
  house: [
    '{kin} in {kintown} borrowed {thing} for one afternoon last spring. I’ve written, and it’s always “somewhere in the cottage.” So is the cat, and nobody has seen that since the harvest either. Would you go and look?',
    'I stayed with {kin} in {kintown}, in one of the cottages. I came home with their pillow and without {thing}. If you’re going that way, could you fetch it? I’d rather that you didn’t mention the pillow.',
  ],
  way: [
    'It was in my bag when I left {next}, and it wasn’t when I got to {town}. I’ve been over the road twice. {thing} must have rolled off to one side, and there’s {one} on that side.',
    'I sat down by the road, going to {next}, and had half of my lunch. Then {one} came and had the other half. I left the plate, I left the cheese, and I left {thing}.',
  ],
  courier: [
    'I gave {thing} to a courier, for {kin} in {kintown}. I said that it was urgent, and it has been urgent ever since. They run past {town} twice a day with it, and they won’t stop to be told that they’ve got the wrong road.',
    'A courier took {thing} off my doorstep, going to {next}, and hasn’t got there. I’ve asked. They’ve seen the courier in {next} too, going by at a run, and looking pleased.',
  ],
  // After a hunt.
  after: [
    '{hunted} left in such a hurry, when you’d done with it, that it dropped what it had been sitting on. That was {thing}! I’d been blaming the lodgers. It must be lying out there by the road to {next}.',
  ],
  afterCollect: [
    'Your cards are lovely. I took them over to {kintown} to show them to {kin}, and there was so much to say about them that I came home without {thing}. It’s in one of the cottages. The cards are here. I’ve checked twice.',
  ],
} as const

/** How something came to be left at each of the landmarks (toys/sights.ts, in that order), as {who} might have. */
export const SIGHT_WORDS: readonly string[] = [
  'There’s a chessboard on the hill, as you’ll know if you’ve been there. I couldn’t see the move. I sat before {sight} until dark, went home, and worked it out in bed. Only then I missed {thing}.',
  'I went to see {sight}, and took a wisp of it, as one does. It’s so light that I came home with a spring in my step and nothing in my hands. {thing} must be up there still.',
  'I leaned on the hand of {sight}, and it was suddenly evening. I ran home for supper. It was noon there. I’d have gone back for {thing}, but I’ve not felt sure of the time since.',
  'I tapped on the glass of {sight}, and someone in there tapped back. I’m not proud of it, but I ran. {thing} is lying where I stood, unless they’ve reached out for it.',
  'I knocked on the shell, up at {sight}, to ask whether anybody was in. It moved. Only an inch, but I’d been leaning on it. I took it at a run from there, and {thing} stayed.',
  'I’d heard that {sight} never breaks, so I stood under it to see. I stood there for an hour. I lost my nerve before it did, and I lost {thing} too, just beside it.',
  'I said good evening to {sight}, as one ought to, and it said good evening back. I said it had turned out nice. I was home before I’d finished the sentence, and {thing} was not.',
  'I tried to blow out {sight}. It’s silly, but everybody does. I blew until I saw stars, and lay down, and walked home very carefully. {thing} was where I lay down.',
  'I played a little on {sight}. I only know the one tune, and it’s a wedding march. Something down there began to hum along. I hope they’ll be very happy. I left {thing} on the grass beside it.',
  'I happened to be passing when {sight} went up. It didn’t go up. It went along. I put down everything I had and lay on it, and then I ran, and I’ve counted since: everything but {thing}.',
  'I knocked on {sight}, and it was warm, and it knocked back. I’ve told nobody but you. I backed away very politely, and I must have put down {thing} to have both hands free for bowing.',
  'I pushed {sight} with one finger. One! It creaked. I’ve never run so fast, and it hasn’t fallen, and I feel foolish, but {thing} is lying right under where it would.',
  'I had a go on {sight}. It goes higher than you’d think. At the top I let go of {thing} so as to hold on with both hands, and I didn’t see where it came down, as I had my eyes shut.',
  'They told me at home not to go on {sight}. I bounced nine times! On the seventh, {thing} left my pocket. I saw it go past, on its way up. I was on my way down. It’ll be close by.',
  'You’ll know {sight}, up on the hill. I didn’t know what it was, so I sat on it to eat my lunch. It sneezed. I’ve got most of the lunch back. {thing} went the other way.',
  'It says not to press {sight}. I didn’t press it. I put {thing} down on it, just to have my hands free, and then I heard a click, and I thought it best to be somewhere else.',
  'I plugged in {sight}, to be helpful, and it thanked me. Then it asked me to hold. I held for an hour and a half. They’ve a nice tune. I walked home humming, without {thing}.',
  'I wound up {sight}, and it was so beautiful that I stood there with my mouth open until all nine had gone round. I walked home looking up. That’s how I came to leave {thing}.',
]

export interface Asks { name: string; notice: string; thanks: string }
export const COLLECT_WORDS = {
  set: [
    { name: 'One of the First', notice: '{set} came out on {day}, and {kin} in {kintown} has some already, and writes to tell me so. Every day. Three cards from it, please, any three, so that I can write back.', thanks: 'I’ve written back! I said “Oh, these old things?”' },
    { name: 'Nobody Asked', notice: 'Nobody in {town} has seen {set} from close by yet. We’ve all stood about since {day}, saying that we’re not that interested. Three cards from it, please, and don’t say who asked.', thanks: 'Ooh. I mean, hm. Yes. Quite nice, if one likes that kind of thing. OOH.' },
  ],
  lost: [
    { name: 'What Hit Us', notice: 'I met {one} on the road to {next}, of the sort that beat you {place} on {day}. I had no luck either. They play {card}, all of them. {count} of those, please. I’d like to read it slowly, sitting down.', thanks: 'So THAT’s what it says! Well, that’s simply unfair. I’ll have it framed.' },
  ],
  about: [
    { name: 'Know Your Neighbor', notice: 'There’s {one} on the road to {next}, and it has played {card} on me twice. Each time I was too surprised to read it. {count} of them, please, and then I’ll be able to say what it’s called as it happens.', thanks: 'I can say it by heart now. It won’t help. But I’ll be the first to know.' },
    { name: 'Fair Is Fair', notice: 'The {kind} that lives by the road to {next} plays {card}, and has never been polite about it. {count} of those for me, please. I mean to walk past, holding them up, and not say a word.', thanks: 'I walked past! It said, “Nice.” I hadn’t expected that. We’re having tea.' },
  ],
  hall: [
    { name: 'From the Second Table', notice: 'Go into the Duelists’ Hall in {next}, and you’ll find {player} at one of the tables, saying that nobody can beat {card}. I’d like to try that from the other end. {count} of them, please.', thanks: 'I’m off to {next}, then! If I’m not back by dark, they were right.' },
    { name: 'A Cure for {next}', notice: '{player} plays at the hall in {next}, and has won with {card} so often that nobody there will sit down any more. {count} of them, please. I’ll sit down. Somebody has to, and I’ve brought a cushion.', thanks: 'I lost, but SLOWLY. They clapped. I’ve left the cushion there for next time.' },
  ],
  taken: [
    { name: 'Always Been in Favor', notice: '{patch} has been {by}’s since {day}, and that’s a short walk from {town}. I think it’s best to look as if we’d been in favor all along. Four different {color} cards for the window, please.', thanks: 'In the window they go. And if anybody else should come, I’ve kept the old ones.' },
  ],
  muster: [
    { name: 'Something to Hide Behind', notice: '{by} is gathering in {patch}, and all {town} has is a gate, a fence and a goose. Four different walls, please. We’ll stand them round about, and hope that nobody looks at them from the side.', thanks: 'They’re up! The goose has inspected them. It has asked for one of its own.' },
  ],
  threat: [
    { name: 'For the People of {besieged}', notice: 'The {foe} is at the gate of {besieged}, and won’t go. They’ve one deck between them over there, and it’s mostly Swamps. Five creatures, please, any at all, and I’ll see to it that they get them.', thanks: 'They’ll go over the wall tonight, in a basket. Not the people. The cards. Well, and a pie.' },
  ],
  game: [
    { name: 'Raising the Stakes', notice: '{kin} in {kintown} and I have played {about} for {years} years. It’s always been for buttons. Now I hear that over there they’ve got bored of buttons. Six commons, please, any at all, so that I’ve something to lose.', thanks: 'Commons! I feel dangerous. I’m four hundred buttons behind, you know.' },
    { name: 'Double or Buttons', notice: 'I’ve played {about} with {kin} in {kintown} for {years} years, and I’ve won once. We were both so surprised that we had cake. Four different creatures, please. I mean to change the game, and I’ll say so when I’m ahead.', thanks: 'I’ve changed the game! I’ve lost at this one too, but it’s a fresh kind of losing.' },
  ],
  kin: [
    { name: 'Not Another Turnip', notice: '{kin} in {kintown} has a birthday, and is fond of {color} cards, or says so, to be kind. Four different ones, please. Last year I sent a turnip. I think that we’d both like to put that behind us.', thanks: 'Perfect. I’ll wrap them in the letter I got about the turnip.' },
    { name: 'Best Foot Forward', notice: '{kin} is coming over from {kintown}, and has only ever heard from me how well I’m doing. Four different {color} cards, please, to leave about the house as if I hadn’t noticed them. I’ve hired a cat.', thanks: 'One on the stairs, one by the soap, two under the cat. It looks so careless!' },
  ],
  owe: [
    { name: 'All Square', notice: 'I’ve owed {kin} in {kintown} {about} for {years} years. We’ve agreed on cards instead. Five creatures, please, any at all, and then I can walk through {kintown} without a false beard.', thanks: 'All square! I’ll miss the beard. I’d begun to get letters addressed to it.' },
  ],
  recipe: [
    { name: 'The Secret of the {dish}', notice: '{kin} in {kintown} won’t give me the recipe for {about}. Not for money, and not for tears. But for three different instants, it seems, there may be something said about the onions. Three, please.', thanks: 'It’s the onions! It was ALWAYS the onions! You don’t put them in!' },
    { name: 'As Good as {kintown}’s', notice: '{kin} in {kintown} makes the best {about} there is, and says so. I’ve made mine nine times now, and the dog has moved out. They play cards while it’s on the stove, I hear. Three different sorceries, please. It can’t hurt.', thanks: 'It hurt a bit. But it’s the best I’ve made! The dog came as far as the gate.' },
  ],
  visit: [
    { name: 'Before I Go', notice: 'I’m going over to {next} to see the hall there, and there’s {one} on that road. I’d rather not meet it with empty hands. Three different {color} cards, please. It needn’t know that I can’t play them.', thanks: 'Look at that! I hold them like this. No? The other way up? Like THIS.' },
    { name: 'The Table in {next}', notice: 'They’ve a card table in {next} with a cloth on it, and we’ve got a barrel. If we can’t have the cloth, we can have better cards. Four different artifacts, please, to lie about on the barrel as if we always had them.', thanks: 'Wonderful. Somebody from {next} came and looked. They’re getting a second cloth.' },
  ],
  // After a hunt.
  after: [
    { name: 'How You Did It', notice: 'Nobody in {town} talks of anything but you and {hunted}. I’d like to see for myself how it goes. {count} {card}, please, which is what its sort play, and I’ll be {hunted}, and somebody can be you.', thanks: 'I was {hunted}, and I won! That isn’t how it went, is it? No.' },
  ],
} as const satisfies Record<string, readonly Asks[]>

/** What a giver says when next met, of the very thing one did for them: {what} is the hunted one's name, or the thing as they speak of it, or what the notice was called. */
export const THANKS = {
  hunt: ['It’s you! There’s been no sign of {what} since {day}. I walk about with my hands in my pockets now.', 'I’ve told everybody how you dealt with {what}. I said that I was there. I hope that’s all right.', 'Do you know what I did this morning? I didn’t think of {what}. Not until just now.'],
  fetch: ['Look who’s here! I’ve shown {what} to everyone in {town}. To some of them twice.', 'I’ve still got {what}! I check every hour. It’s made me rather slow at everything else.', 'I’ve told {what} all about you. There’s little else to do of an evening, now that I needn’t look for it.'],
  collect: ['Those cards you brought me on {day}! I count them at night. They’re all there. I sleep so well.', 'I showed your cards to the neighbors. They asked where I’d got them. I just smiled. It drives them wild.', 'You’ll be glad to hear that the cards you brought are being looked at daily. Mostly by me.'],
}
/** And what somebody of theirs says of it, in another town: {giver} is how they call them, with {town}, where the notice hung. */
export const HEARD = {
  hunt: ['You’re the one who saw to {what}! {giver} in {town} wrote me three pages about it. You’re on the third.', '{giver} in {town} says that {what} won’t trouble them any longer, and that it was you. I’d have thought you’d be bigger.', 'I had a letter from {giver}, over in {town}. No more {what}! There was a drawing of you in it. It doesn’t do you justice, or the hat.'],
  fetch: ['{giver} in {town} has {what} back, I hear, and it was you who went for it. We’d all promised to look. None of us did.', 'You found {what}! {giver} in {town} has written to the whole family. I got two letters. The second only said “It’s here!”'],
  collect: ['{giver} in {town} wrote that you brought those cards. I’m to come and see them. I’m to wash my hands first.', 'You’re the one with the cards! {giver}, over in {town}, says you can be asked for anything. I wouldn’t let that get about.'],
}
/** How somebody brings up in the street what they have hung on the board: {what} is as above. */
export const OFFERS = {
  hunt: ['Excuse me. It’s about {what}. I’ve put it up on the board as well, but since you’re here.', 'You’ve cards with you! Then may I show you something? It’s to do with {what}.'],
  fetch: ['You get about, don’t you? I’ve lost something. It’s on the board, but let me show you.', 'You wouldn’t be going that way, would you? It’s about {what}.'],
  collect: ['I’m looking for some cards. It’s all up on the board, but have a look, since you’re here.', 'You look like somebody with cards to spare. No? I’ll show you anyway.'],
}
