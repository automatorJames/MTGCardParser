import type { HatKey } from '../../art/hats.ts'

// What the hats are called, where they come from and what is said of them. Their pictures are in art/hats.ts, by the same key.

export interface HatWords {
  key: HatKey
  name: string
  /** What the hatter asks for it, in coins. */
  price: number
  /** The look of the creature that drops it, the key of the guardian who gives it up, or where else it is had. */
  from: string | 'shop' | 'bounty' | 'night' | 'sundial'
  blurb: string
  /** What townsfolk say on seeing it worn. */
  opinions: string[]
}

export const HAT_WORDS: HatWords[] = [
  { key: 'straw', name: 'The Sensible Straw', price: 25, from: 'shop', blurb: 'Keeps off the sun. The daisy isn’t part of it. The daisy just likes it there.',
    opinions: ['Now that’s a hat. No surprises in it. I looked.', 'My goat would like a word with you about lunch.', 'You look like someone who knows when to plant beans.', 'Is the daisy extra, or did you grow it yourself?', 'A hat that stays a hat. You don’t see many these days.', 'I had one just like it, until the goat.'] },
  { key: 'propeller', name: 'The Slight Advantage', price: 60, from: 'shop', blurb: 'Lifts the wearer by an amount too small to measure. The hatter has measured.',
    opinions: ['Does it go backward if you walk backward?', 'I can feel a breeze. Thank you, it was close in here.', 'You were nearly an inch off the ground just then. Nearly.', 'My grandfather flew one of those. Well, he fell in one.', 'I’d like to be taken seriously too, but I’d rather have that.', 'If you take off, wave. Nobody ever waves.'] },
  { key: 'feather', name: 'The Tall Tale', price: 45, from: 'llanowarElves', blurb: 'The feather is from a bird this big. No, bigger.',
    opinions: ['Do you rob the rich, or is it only the feather?', 'Somewhere there’s a very cold parrot.', 'You look ready to leap out of a tree. Please use the stairs.', 'That feather came round the corner well before you did.', 'My cousin the elf says you’re wearing it correctly. High praise.', 'I sneezed when you walked by. I’m not blaming anyone.'] },
  { key: 'tam', name: 'Tim’s Second-Best Cap', price: 70, from: 'prodigalSorcerer', blurb: 'Gives off one spark at a time. It will reach anything, and hardly hurt it.',
    opinions: ['It stung me! A little. I’ve had worse from a cardigan.', 'There are some who call that hat Tim.', 'It sparked at my candle and lit it. How much for two?', 'You could annoy a dragon with that. For about a week.', 'It’s very purple, isn’t it? No, no. It’s very purple.', 'My nephew studied magic for nine years. He can do that too.'] },
  { key: 'halo', name: 'Serra’s Spare', price: 160, from: 'serraAngel', blurb: 'Hovers. If it ever settles, take a moment to think about what you did.',
    opinions: ['You’re an angel. Well, you’re dressed as a bit of one.', 'It dimmed just now. What were you thinking about?', 'Would you hold my ladder? I feel you’d hold it properly.', 'Handy for reading in bed, I’d imagine.', 'I told you all my secrets and you’d only asked the time.', 'The little wings are trying so hard. Good for them.'] },
  { key: 'wurm', name: 'The Unfinished Meal', price: 85, from: 'crawWurm', blurb: 'It started at the top and dozed off. Best not to hum.',
    opinions: ['Don’t panic, but something has begun eating you.', 'Does it get the hat, or do you?', 'It blinked at me. I blinked back. I think we’re engaged.', 'Lovely teeth. The one underneath has nice teeth too.', 'You’re very calm. I’d be calm too, if it were asleep. It is?', 'So it swallowed your pride first. They always do.'] },
  { key: 'toadstool', name: 'The Damp Parasol', price: 55, from: 'thallid', blurb: 'Grew on a rock until it met you. The snail comes with it, slowly.',
    opinions: ['You shouldn’t eat that. You probably shouldn’t wear it, either.', 'The snail’s overtaken you twice. I’ve been counting.', 'Is it raining under there? It sounds like it’s raining.', 'My uncle sat on one of those. He’s very relaxed now.', 'Three pixies asked me if you’re to let.', 'You smell of forest. The good part of the forest, mostly.'] },
  { key: 'balloon', name: 'The Forward Observer', price: 140, from: 'goblinBalloonBrigade', blurb: 'One goblin, one balloon. He steers. He has not mentioned this to you.',
    opinions: ['The little fellow up there says to turn left. I wouldn’t.', 'Does he pay rent?', 'He saluted me! I’ve never been saluted. I went red.', 'So which of you is wearing the other?', 'He dropped a turnip on me. He seems to think we’re at war.', 'I always wanted a view. I never thought of standing under one.'] },
  { key: 'topper', name: 'Gregory’s Day Off', price: 130, from: 'percival', blurb: 'A plain top hat from in front. Ask someone behind you.',
    opinions: ['Very smart. Good day to you. And, er, to him.', 'You’ve something on the back of your hat. It’s a grin.', 'I walked behind you all the way here. Never again.', 'Tall, dark and not all yours, by the look of it.', 'Your hat winked at my wife. She’s been humming ever since.', 'A gentleman’s hat. It asked me to say so.'] },
  { key: 'toque', name: 'Chef Brimble’s Lid', price: 95, from: 'brimble', blurb: 'There was soup in it. There still is. It’s coming along.',
    opinions: ['It’s bubbling. Should it be bubbling? I’m not hungry.', 'I’ll have the fish. Oh! I am sorry. I saw the hat.', 'Something smells wonderful. It isn’t you, but don’t stop.', 'You’ve a little soup on your... no, all over. Never mind.', 'I once ate at Brimble’s. I’m told I enjoyed it.', 'A cook who carries a sword. That explains the pies.'] },
  { key: 'nest', name: 'The Long Wait', price: 110, from: 'oswin', blurb: 'The robin was here first, and would like you to walk more evenly.',
    opinions: ['Shh! You’ll wake him. Oh, he’s up. Morning, Kevin.', 'You’ll have to stand very still come spring.', 'He’s looking at me as if I were a worm. I had plans today.', 'My mother said a bird would nest in your hair. She was close.', 'Do you get the eggs, or is that a sore subject?', 'He sang at my window, so I followed. It’s been two miles.'] },
  { key: 'knit', name: 'Nana’s Number Forty-One', price: 90, from: 'nana', blurb: 'Knitted for a grandchild with antlers. You’ll grow into it, dear.',
    opinions: ['Somebody loves you very much, and can’t measure heads.', 'You’re warm, you’re loved, and you won’t fit through my door.', 'Is that a moose, or are you just pleased to be indoors?', 'I hung my coat on you. I do apologize. Would you mind waiting?', 'I dropped a stitch just looking at it. Beautiful work.', 'My nana knitted me one too. I wear mine at home, alone, happily.'] },
  { key: 'windup', name: 'The Unstoppable Hat', price: 120, from: 'gormagog', blurb: 'Goes for nine minutes on one winding. Then somebody has to find the key.',
    opinions: ['You’re ticking. Is that all right? Is it counting down?', 'Turn round and I’ll wind you up. Oh, you came wound up.', 'FEAR ME, it says inside the brim. And a size.', 'A fierce hat. A small, fierce, reasonably priced hat.', 'I set my clock by you this morning. Now it’s got horns.', 'What happens when it runs down? Do you get to sit?'] },
  { key: 'house', name: 'The Upstairs', price: 220, from: 'ottoline', blurb: 'One room, warm fire, no garden. Curiously, there is always somebody in.',
    opinions: ['You’ve left a light on.', 'I knocked on your hat and a voice said, “We’re eating.”', 'Two windows and a chimney! What are they asking for it?', 'I make it noon. Your forehead makes it half past.', 'Property’s going up. I just saw it go up the hill.', 'If you’re ever lonely up there, I play cards. I’m very small.'] },
  { key: 'rooster', name: 'The Early Alarm', price: 150, from: 'reveille', blurb: 'Goes off at dawn, wherever the dawn is, and whoever you’re with.',
    opinions: ['So it was you. This morning. At four.', 'Why did you cross the road? I’ve waited years to ask someone.', 'The hens are asking about you. I’m only passing it on.', 'Go carefully past Brimble’s. He does a roast on Sundays.', 'It’s nice to see someone who’s truly a morning person.', 'I got up, washed and dressed, and it was only you going by.'] },
  { key: 'wig', name: 'The Second Opinion', price: 175, from: 'quorum', blurb: 'Whoever wears it is in the right, and must then listen to why not.',
    opinions: ['Not guilty! Sorry. Habit.', 'You’ve gone very white. Was it something I said?', 'My brother owes me a goose. Could you rule on that?', 'I object to it, but very respectfully.', 'All rise! No? Just me, then. My knees thank you for nothing.', 'There’s a mouse in the left side. He says he’s a witness.'] },
  { key: 'crown', name: 'The Loose Crown', price: 400, from: 'ossric', blurb: 'Solid gold, one careless owner, dead or in perfect health.',
    opinions: ['Your Majesty! Your Majesty’s hat is falling off.', 'If you’re the king, there’s a hole in my road. It has a name now.', 'Heavy is the head, they say. How’s the neck?', 'I curtsied before I saw your shoes.', 'It suits you. It suited the skeleton too, mind.', 'Shall I make that out to “the Crown,” or to you?'] },
  { key: 'volcano', name: 'The Slow Simmer', price: 260, from: 'simmer', blurb: 'Perfectly calm. PERFECTLY calm. Stand back a little.',
    opinions: ['Would you stand by my kettle a minute? Closer. Lovely.', 'You seem upset. No? Only you’re erupting.', 'I’ve a cousin who builds on those. The view is wonderful, briefly.', 'You’ve a bit of ash on your shoulder. And on my roof.', 'No, no, you go first. I insist. Please go first.', 'It must be such a comfort in winter, and such a worry.'] },
  { key: 'acorn', name: 'The Oak, in Part', price: 190, from: 'quercus', blurb: 'Give it four hundred years and stand somewhere with good soil.',
    opinions: ['You’ve sprouted! And so young.', 'A squirrel just asked me for your address. I said nothing.', 'Come and stand in my garden. I’ll bring you water, and a chair.', 'It’s grown since Tuesday. Have you?', 'I’d like to sit in your shade someday. No rush.', 'From little hats, as they say. I forget the rest.'] },
  { key: 'nightcap', name: 'A Bit of the Night', price: 65, from: 'night', blurb: 'The star on the end was up there last week. Nobody has said anything yet.',
    opinions: ['Oh! Did I wake you?', 'The sky’s one short, and here you are, whistling.', 'I yawned as soon as I saw it. I’m yawning now. Stop it.', 'You can’t be sleepwalking. You’re far too good at doors.', 'It’s three in the afternoon, dear. I’m not judging. I’m jealous.', 'Make a wish on it, quick, before you turn round.'] },
  { key: 'candle', name: 'The Night Shift', price: 75, from: 'night', blurb: 'Fast asleep and burning at one end. You’ll know someone like that.',
    opinions: ['Had a bright idea, have you?', 'Lean over a little? I can’t find my other shoe.', 'Happy birthday! Is it not? Somebody should blow it out, then.', 'You’re dripping. It’s fine. It’s sealing my letter.', 'It’s smiling in its sleep. I could watch it until it’s gone.', 'Please don’t come in to see the hay.'] },
  { key: 'fedora', name: 'One Ordinary Hat', price: 80, from: 'night', blurb: 'There is no raccoon in this hat. If asked, the hat has a mortgage.',
    opinions: ['Is that a tail? No? My mistake. It waved, that’s all.', 'I’d trust you with my life, but not with my trash.', 'You washed that apple twice. I respect it.', 'Mysterious stranger, small gray ears. I’ll tell the watch.', 'I offered you a cookie and your hat took it.', 'You look like a detective. The hat looks like the culprit.'] },
  { key: 'bowl', name: 'The Goldfish on Loan', price: 125, from: 'bounty', blurb: 'Her name is Duchess. She has never seen you before in her life.',
    opinions: ['She swam all the way round to look at me. Twice!', 'Isn’t it heavy? She looks like she eats well.', 'Don’t bow. Whatever happens, whoever comes, don’t bow.', 'I told her my troubles. She’d forgotten by the end. Bliss.', 'My cat has asked me to invite you in.', 'You slosh. I say it with affection.'] },
  { key: 'cat', name: 'Somebody’s Cat', price: 300, from: 'bounty', blurb: 'You didn’t choose it. It’s warm, it’s asleep, and you live here now.',
    opinions: ['That’s my cat. No, no. She’s made her choice.', 'Don’t move! Oh, you’ve been moving. How is she letting you?', 'It opened one eye at me, and I apologized. I don’t know for what.', 'I can hear it purring from here. My teeth like it.', 'She has a bed. I bought her a bed. It was a good bed.', 'You’re not wearing a cat. You’re being sat on, in public.'] },
  { key: 'beard', name: 'Eleven Years or So', price: 100, from: 'sundial', blurb: 'It came in all at once. There may be a spoon in it.',
    opinions: ['Weren’t you younger this morning?', 'Is it a real one? May I pull it? May he pull it?', 'You must be terribly wise. What’s for supper?', 'My uncle had a beard like that. In the end it went off without him.', 'You’ve got a bit of soup. No, lower. Lower. There’s quite a lot of soup.', 'You leaned on that sundial, didn’t you? They always do.'] },
]

/** What anyone may say of any hat, of a bare head, of the same hat too many days running, and of another than last time. */
export const REMARKS: { any: string[]; none: string[]; same: string[]; changed: string[] } = {
  any: [
    'Nice hat. I say that to everyone, but I meant it just then.',
    'Tip it to me again. Nobody does it since the wind of last spring.',
    'I’ve a hat too. It’s at home. It wouldn’t have liked this weather.',
    'Is that how they’re wearing them now? On top?',
    'I would never dare. That’s a compliment. I think it’s a compliment.',
    'You’re taller than I’d heard. Oh, I see. Part of you is hat.',
    'If you ever tire of it, I know a turnip it would suit.',
    'My mother always said to look at the hat, then count the spoons.',
    'Somebody in the next town has the same one. She looks worse in it.',
    'Hats off to you! Well, not off. You know what I mean.',
  ],
  none: [
    'No hat? In this economy?',
    'So that’s what the top of you looks like. Huh.',
    'You’ve lost your hat. You never had one? Then I’m sorry for your loss.',
    'A bare head! My grandmother would have put a tea cozy on you.',
    'There’s a leaf in your hair. That’s what hats are for, you know.',
    'You look like a person in a painting before they’ve painted the hat.',
    'The hatter was asking after you. He sounded worried.',
    'Brave of you, with all these pigeons.',
    'Lovely hair. Shame to keep it out in the open like that.',
    'I nearly didn’t know you. Then I saw it was only your head.',
  ],
  same: [
    'That hat again. No, it’s nice that something in life is certain.',
    'Do you two ever take a day apart?',
    'I’ve named your hat. I see it more than I see my brother.',
    'We had a bet on whether it comes off. I need you not to say.',
    'Does it know there are others in the shop?',
    'They’ve started giving directions by your hat. Do be careful.',
    'You’ve worn that so long, it’s started to look right.',
    'Is it stuck? You can tell me. My uncle had one that was stuck.',
    'My little one drew you. It’s mostly hat. It’s only the hat.',
    'It’ll want its own chair at supper soon.',
  ],
  changed: [
    'New hat! Turn round. Now turn back. Well, there you are.',
    'What happened to the other one? No, don’t. I’d only grown fond.',
    'I’d just got used to the last one, and you do this to me.',
    'You’ve changed. It’s the hat. It’s only the hat. What a relief.',
    'I waved at the old hat yesterday and feel I should say something.',
    'A different one! Some of us have to make one last until the funeral.',
    'Oh, it’s you! I’d have been ruder if I’d known.',
    'Better. The last one never looked me in the eye.',
    'Two hats! Listen to me. What would a person do with two hats?',
    'I liked the old one. I’ll like this one too, but I’ll need until Friday.',
  ],
}
