// Who is out after dark. They fight, and don't duel: each has one move, which its body gives away beforehand.
// What they look like is in src/art/beasts/robbers.ts, under `look`. A move is painted there as three further steps, POSE.windup (4) for as long as
// `windup` lasts, POSE.strike (5) for the blow, and POSE.dizzy (6) for a robber that has been answered or has missed. The signpost has POSE.hidden (7) besides, until someone is near.

export interface Robber {
  key: string
  look: string
  name: string
  title: string
  /** How many blows it takes. */
  hearts: number
  /** As a multiple of the player's walk. */
  pace: number
  steals: 'coins' | 'card' | 'both'
  /** `tell` is what one sees coming, `what` is what comes and how to answer it; `windup` is in seconds, `reach` in tiles; `leap` when a jump clears it. */
  move: { name: string; tell: string; what: string; windup: number; reach: number; leap: boolean }
  lines: { spot: string[]; snatch: string[]; caught: string[]; beaten: string[] }
}

export const ROBBERS_CAST: Robber[] = [
  // Three raccoons who would like it noted that they are one man.
  {
    key: 'underwoods', look: 'underwoods', name: 'Mr. Underwood', title: 'One Ordinary Man', hearts: 3, pace: 0.85, steals: 'both',
    move: { name: 'Timber', tell: 'The hat comes off, three pairs of eyes go wide, and the whole of him leans back.', what: 'He falls on you full length, all three of him. Step aside, and they are a heap.', windup: 0.9, reach: 2.6, leap: false },
    lines: {
      spot: ['Good evening, fellow adult. I also have a mortgage.', 'Do not mind my stomach. It is just looking at you.', 'I am one man. Ask any of me.'],
      snatch: ['Business! We did a business!', 'My lower half thanks you for your custom.', 'Left foot! LEFT! No, your OTHER left!'],
      caught: ['He said run. I said I was the arms!', 'Take it. We were only going to wash it.', 'In our defense, none of us could see.'],
      beaten: ['Every raccoon for himself! Sorry. Every MAN.', 'I am beside myself. Both of me.', 'Tell our wife we were tall.'],
    },
  },
  // A gentleman, though late. He has never robbed anyone without asking.
  {
    key: 'hush', look: 'hush', name: 'The Late Mr. Hush', title: 'Gentleman, Formerly', hearts: 3, pace: 0.9, steals: 'card',
    move: { name: 'The Low Bow', tell: 'He takes off his hat, holds it high, and bends at the waist.', what: 'The hat sweeps along the ground, and what it passes under falls in. Jump it.', windup: 1, reach: 1.8, leap: true },
    lines: {
      spot: ['Forgive the hour. Might I rob you?', 'My card. And now, if I may, yours.', 'Do say if this is a bad time to be haunted.'],
      snatch: ['Too kind. I shall send a note.', 'Much obliged. Do not get up. I never do.', 'I would shake your hand, but mine are not attached.'],
      caught: ['Quite right. I had it only on approval.', 'How embarrassing. I have gone quite white.', 'Your card, with my regrets, and some ectoplasm.'],
      beaten: ['Well struck. I have not felt a thing since 1814.', 'I shall see myself out. Through this tree, I think.', 'I die as I lived. Then as I died. It is a habit.'],
    },
  },
  // Stands by the road and says TOWN. There is no town.
  {
    key: 'dennis', look: 'dennis', name: 'Dennis', title: 'Pillar of the Community', hearts: 4, pace: 0.7, steals: 'coins',
    move: { name: 'All Roads Lead to You', tell: 'Every arrow on him swings round to point the same way: yours.', what: 'He spins like a weathervane in a gale, too high to jump. Back away until he runs down.', windup: 0.8, reach: 1.7, leap: false },
    lines: {
      spot: ['TOWN: 2 miles. YOUR PURSE: 0 miles.', 'You read me. Hardly anyone reads anymore.', 'Turn left. No, my left. Hold still.'],
      snatch: ['Toll road!', 'You were warned. It was on the back.', 'Sorry. It was a sign.'],
      caught: ['I wanted to see where the road went.', 'All right. I am not from around here either.', 'I only ran because I was pointing that way.'],
      beaten: ['I have lost all sense of direction.', 'Tell the crossroads it was only ever a post to me.', 'I shall go straight. It is what it says on me.'],
    },
  },
  // Nobody has ever failed to catch him. He puts it down to bad luck.
  {
    key: 'fingers', look: 'fingers', name: 'Slow Fingers', title: 'Fastest Snail in Prison', hearts: 5, pace: 0.4, steals: 'both',
    move: { name: 'Safe Deposit', tell: 'He pulls himself in, the bolt goes over, and two eyes look out of the slot.', what: 'The safe comes sliding along the ground, straight on, and stops for nothing. Hop over it.', windup: 1.1, reach: 4.5, leap: true },
    lines: {
      spot: ['Freeze! No, take your time. I will be right there.', 'I followed you all day. You were in that inn.', 'Nobody move. It would help me enormously.'],
      snatch: ['So long! Eat my slime!', 'See you never! Or in a minute, by that rock.', 'Now to vanish into the night. By about dawn.'],
      caught: ['How? I had nearly a yard on you!', 'You must have had a horse.', 'I took a wrong turn. Four hours ago.'],
      beaten: ['The combination is one, one, one. Do not laugh.', 'I am going back into my shell. It has a lock.', 'You will be hearing from my lawyer. By spring.'],
    },
  },
  // Holes in every wardrobe in five lands, and still no idea how to stop looking at the lamp.
  {
    key: 'lapel', look: 'lapel', name: 'Dusty Lapel', title: 'Terror of the Wardrobes', hearts: 2, pace: 1.1, steals: 'card',
    move: { name: 'Dust-Up', tell: 'It hangs still in the air with its wings straight up, glittering.', what: 'The wings come down and a cloud of dust goes out in front. Be behind it, where there is none.', windup: 0.7, reach: 2, leap: false },
    lines: {
      spot: ['Is that wool? Do not lie to me. Is that WOOL?', 'I smell a cardigan. And a rare.', 'Stand clear! I cannot steer and look at this lamp!'],
      snatch: ['Chocks away! What are chocks?', 'I do not even play. I just eat the corners.', 'Mine! Now for the moon! Is that the moon?'],
      caught: ['I would have made it, but somebody lit a window.', 'Have it back. It tasted of shuffling.', 'I was circling. That is a kind of escaping.'],
      beaten: ['Go on without me, lamp.', 'I can see a light. No, that is mine.', 'Remember me whenever your socks have a hole.'],
    },
  },
  // Mrs. Dimity went to bed in the spring. What lives underneath takes her out for the air, and pays its way.
  {
    key: 'dimity', look: 'dimity', name: 'Under Mrs. Dimity', title: 'The Thing, and the Bed It Came With', hearts: 6, pace: 0.65, steals: 'both',
    move: { name: 'Turn-Down Service', tell: 'Two great arms lift the bed high overhead, Mrs. Dimity and all.', what: 'Down it comes, and the ground jumps in a ring all round. Be in the air when it does.', windup: 1.2, reach: 2.8, leap: true },
    lines: {
      spot: ['Shh. She has only just gone off.', 'You left your foot out of the covers once. I remember.', 'Do you check under yours? You should. He is lonely.'],
      snatch: ['For the sock collection.', 'It goes under the bed. Everything goes under the bed.', 'Thank you. Mind the slippers.'],
      caught: ['Take it, only stop shouting. You will wake her!', 'Fine. But I am keeping the dust.', 'You want to reach under here for it? Really? Oh.'],
      beaten: ['Ow. Quietly, ow.', 'I want to go home. I want to be under it.', 'Is she still asleep? Good. Then nobody saw.'],
    },
  },
  // There are two moons on some nights. One of them has a wallet.
  {
    key: 'otherMoon', look: 'otherMoon', name: 'The Other Moon', title: 'Definitely in the Sky', hearts: 4, pace: 0.8, steals: 'card',
    move: { name: 'Cast Off', tell: 'The rod goes back over his shoulder, and the star on the line swings behind him.', what: 'A long cast straight ahead, farther than one thinks. Step to one side of the line.', windup: 0.9, reach: 5, leap: false },
    lines: {
      spot: ['Do not mind me. I am the moon. Look at the tide.', 'Oh, that one? That is my understudy.', 'I am very far away. That is why I look close.'],
      snatch: ['One small step for me. Eleven for you.', 'I control the tides, and this is going out.', 'It is only a phase you are going through.'],
      caught: ['The moon does not run. It was the ground.', 'Shine borrowed is shine returned. Fine.', 'You cannot arrest the moon! There is no moon jail!'],
      beaten: ['Pay no attention to the mole behind the moon.', 'I am waning. Look at me. This is waning.', 'Watch the paint! It took me two coats!'],
    },
  },
  // Every coach road's terror, so long as the cat is in the mood.
  {
    key: 'crumpet', look: 'crumpet', name: 'Captain Crumpet', title: 'The Highwaymouse', hearts: 3, pace: 1.15, steals: 'coins',
    move: { name: 'Stand and Deliver', tell: 'The cat goes flat in front, her eyes go black, and her behind begins to wiggle.', what: 'A pounce, high and long, that cannot turn. Run in under it, and hit whoever lands.', windup: 0.8, reach: 3.2, leap: false },
    lines: {
      spot: ['Your money or your cheese!', 'Stand and deliver! Do not pet the horse!', 'You have heard of me. I am the one with the cat.'],
      snatch: ['Ride, Buttercup! Ride! Buttercup, ride. Please.', 'They will sing of this! In a very high voice!', 'Keep the change! No, wait. I meant me.'],
      caught: ['She saw a leaf. What could I do?', 'You were lucky. She was hungry, and I was near.', 'Blast. Betrayed by a sunbeam. At NIGHT.'],
      beaten: ['Buttercup? Avenge me! Buttercup, stop washing.', 'I have two words for you, and they are both squeak.', 'I shall be back! After her nap!'],
    },
  },
  // It is not robbery if there is a receipt.
  {
    key: 'overdue', look: 'overdue', name: 'Madam Overdue', title: 'Night Librarian', hearts: 4, pace: 0.75, steals: 'card',
    move: { name: 'The Look', tell: 'Her wings go up, and her eyes grow, and grow, and are still growing.', what: 'Whoever is in front when they are full stands rooted, all pockets open. Don\'t wait: hit her first.', windup: 1.3, reach: 3.5, leap: false },
    lines: {
      spot: ['You have had that card out since Tuesday.', 'Shh. I can hear you owning things.', 'Whooo has not paid? I know who. It was rhetorical.'],
      snatch: ['Returned. In poor condition, I may add.', 'There is a waiting list for this. I am on it.', 'Your receipt. Your fine. Your stern look.'],
      caught: ['Very well. It is renewed. Once.', 'I will have you know this is a quiet chase.', 'Two weeks. And do NOT fold the corner.'],
      beaten: ['Oh! My place! I have lost my PLACE!', 'This will go in your file. It is a large file.', 'We are closing. I am closing. Good night.'],
    },
  },
  // Knee high, and the only one of them who works better in the dark, being the reason for it.
  {
    key: 'wick', look: 'wick', name: 'Little Wick', title: 'Who Goes Out at Night', hearts: 1, pace: 1.05, steals: 'coins',
    move: { name: 'Lights Out', tell: 'He puts himself out. There is a thread of smoke, and one red ember going round you.', what: 'He lights again right beside you, all at once. Watch the ember, and be elsewhere.', windup: 1, reach: 1.2, leap: false },
    lines: {
      spot: ['I am a very small arson.', 'Hands up! Higher! No, I still cannot see them.', 'I have all night. Well. About two inches of it.'],
      snatch: ['And I am out!', 'Hot money! Hot money! Ow! Hot money!', 'Hee hee! Drip drip drip!'],
      caught: ['You followed the drips. Everyone follows the drips.', 'Do not blow. We can talk. Please do not blow.', 'It is not even my birthday!'],
      beaten: ['I am having a meltdown.', 'That is it. I am at the end of my wick.', 'Make a wish, you big bully.'],
    },
  },
]
