import type { Guardian } from './types.ts'

/** The lords of the six keeps: one for each color, and one in the Quiet Engine. */
export const KEEPS: Guardian[] = [
  // A colossal rooster in full plate, who has never once risked finding out.
  {
    key: 'reveille', look: 'reveille', name: 'Marshal Reveille', title: 'Who Raises the Sun', colors: [0], home: 'keep',
    lines: {
      greet: ['Halt! Do you see that sun? I did that. Every morning. You are welcome.', 'I had one day off, once. They call it the night.', 'Speak up. I have stood next to myself for forty years.'],
      begin: ['Up! Up! Everybody up! It is a duel!', 'I shall be brief. I have a dawn at five.'],
      win: ['Cock-a-doodle-DONE. Dismissed!', 'Go to bed. I shall tell you when it is tomorrow.'],
      lose: ['Beaten? Then tomorrow is canceled. Tell the farmers.', 'I am going back to bed. Let us all see how you like the dark.', 'My voice cracked. You heard nothing. NOTHING.'],
      after: ['I overslept. It came up anyway. We do not speak of it.', 'I have looked into it. The sun rises for me out of habit.'],
    },
    cheat: [
      'I have been up since three. I already have a land out. You had the same morning I did.',
      'One land before breakfast, as ever. And whatever flies in my house flies better. For you as well!',
      'A land before breakfast, as ever. And in this citadel everyone in white stands up straighter. EVERYONE.',
    ],
  },
  // An octopus in a judge's wig whose arms each have a vote, and use it.
  {
    key: 'quorum', look: 'quorum', name: 'Madam Quorum', title: 'Speaker for All Eight', colors: [1], home: 'keep',
    lines: {
      greet: ['One moment. The arms are voting on whether we have seen you.', 'You have the floor. Please do not drip on it. That is our job.', 'Arm Five moves that we eat the visitor. Arm Five is out of order.'],
      begin: ['All in favor of a duel? Eight. Opposed? Also eight. They get excited.', 'Let the minutes show that they started it.'],
      win: ['Carried, eight to one. You were the one.', 'Any other business? No? Then you may be washed out.'],
      lose: ['Arm Six played that card without consulting anyone. There will be an inquiry.', 'We demand a recount. We demand eight recounts.', 'The motion fails. So does the plumbing. Mind the stairs.'],
      after: ['Arm Six has been re-elected. We do not know how.', 'Arm Three would like to shake your hand. So would Two. Allow an hour.'],
    },
    cheat: [
      'It has been moved and seconded that we draw an extra card. Arm Two is holding it.',
      'Two extra cards for the chair. The vote was close. Arm Four wanted nine.',
      'Two extra cards, and a small fee for approaching the bench. Attackers pay at the desk.',
    ],
  },
  // A towering skeleton king whom nobody dares to tell.
  {
    key: 'ossric', look: 'ossric', name: 'King Ossric the Hale', title: 'In Perfect Health, Thank You', colors: [2], home: 'keep',
    lines: {
      greet: ['Forgive me if I do not get up. A slight chill. I have had it since the plague.', 'You are staring. Yes, I have lost weight. Everyone is too polite to mention it.', 'My physician says he has never seen a case like mine. Then he fainted.'],
      begin: ['A little exercise! It keeps the color in my cheeks.', 'Do not go easy on me. I am as fit as the day I was buried in work.'],
      win: ['There! Not even out of breath. I never am, these days.', 'You look pale. You should take better care of yourself.'],
      lose: ['I feel it in my bones. Odd. I feel everything in my bones.', 'That took something out of me. Would you look for it? It may be under the chair.', 'Beaten! And I had not lost so much as a cold in three hundred years.'],
      after: ['I have taken up soup. It goes straight through me.', 'Does it seem quiet to you? I used to have a sort of thumping, just here.'],
    },
    cheat: [
      'I start with twenty-four life. Clean living. I have not touched food in ages.',
      'Twenty-seven life, and my personal trainer stands beside me. He is very thin. I envy him.',
      'I begin with the same life as you. It\u2019s all the rage. But the moon is bad tonight, which suits my complexion.',
    ],
  },
  // A volcano of a duchess who has been told to count to ten.
  {
    key: 'simmer', look: 'simmer', name: 'Grand Duchess Simmer', title: 'Who Is Perfectly Calm', colors: [3], home: 'keep',
    lines: {
      greet: ['I\u2019m calm. This is my calm voice. That was a lake until Tuesday.', 'Wipe your feet. Or don\u2019t. I\u2019m working on not minding. WIPE THEM.', 'My doctor said to picture somewhere peaceful. I did. It\u2019s on fire now.'],
      begin: ['One. Two. Three. You know what? Three is plenty.', 'I\u2019m going to breathe in. You\u2019ll want to be elsewhere for the out.'],
      win: ['There. I let it out. I feel wonderful. Where did you go?', 'You see? Nobody was hurt. Nobody I was fond of.'],
      lose: ['I\u2019m not angry. That\u2019s steam. It\u2019s a different thing.', 'Four, five, six... why is there never a seven when I need one?', 'Well played. That vase was ugly anyway. So was that wall. And that hill.'],
      after: ['I got to eight yesterday! Then someone congratulated me.', 'I\u2019ve taken up knitting. The needles melted. I was very good about it.'],
    },
    cheat: [
      'I got up too quickly this morning and now there\u2019s an extra mountain. It\u2019s mine.',
      'I begin with a mountain, and it\u2019s warm in here: every land gives a little more. Yours too. I share.',
      'I begin with a mountain. And in my house everything hurts twice as much. I find it saves time.',
    ],
  },
  // An acorn with a crown. It is only a matter of time.
  {
    key: 'quercus', look: 'quercus', name: 'Quercus the Eventual', title: 'King of the Forest, Four Hundred Years from Now', colors: [4], home: 'keep',
    lines: {
      greet: ['Do not look for the king. You have found him. He was very nearly under your boot.', 'Kneel! In four hundred years you will be so glad you did.', 'You stand in my shade. It is not here yet, but you stand in it.'],
      begin: ['I shall crush you! Not today. But put it in your diary.', 'Look upon the mightiest oak in the world, and use your imagination.'],
      win: ['Felled! And I have not even got bark.', 'Remember this day. I will. I will have a ring for it.'],
      lose: ['Laugh now. I will be extremely tall at your funeral.', 'I was distracted. There was a squirrel. There is ALWAYS a squirrel.', 'A setback of one afternoon. I have budgeted for a century of them.'],
      after: ['I have grown a leaf since you were here. Do not touch it. You may look at it.', 'When I am a ship, you may ride on me. When I am a table, no elbows.'],
    },
    cheat: [
      'That is not a wall. That is my uncle. He is staying to watch.',
      'My uncle the wall is here again, and he has brought a forest. It was on his way.',
      'A forest, one card more, five more life, an old aunt made of roots. And the sap is up. Yours too. Enjoy it.',
    ],
  },
  // A clockwork tyrant lizard whose key is in the one place its arms will never reach.
  {
    key: 'rexTacet', look: 'rexTacet', name: 'Rex Tacet', title: 'The Quiet King, Wound Once', colors: [], home: 'keep',
    lines: {
      greet: ['Tick. Visitor. Do not run. Running makes me chase. Chasing costs six turns.', 'Wound once. Long ago. Every word is spring. You are. Expensive.', 'There is a key. In my back. You see my arms. You see the problem.'],
      begin: ['I had been saving this. For something. You will do.', 'Do not make me roar. I have one. I would like to keep it.'],
      win: ['Tock.', 'Tell the small loud one, at the pass. Rex won. Somebody winds him daily. I can hear it. From here.'],
      lose: ['Slower now. It is all right. It was a good... tick. To spend.', 'What are you doing? Behind me. Is that... the key? Oh. Oh!', 'Nobody ever thought to ask. They all just screamed. Left a bit.'],
      after: ['Tick tick tick! I have so much to say! I have been wanting to say it since the ice!', 'Listen. No, do listen: rawr. I can do that WHENEVER I LIKE now.'],
    },
    cheat: [
      'One workshop. Already running. I left it on. Nine hundred years ago.',
      'One ring. Like a small sun. It winds the others. It cannot wind me. I tried.',
      'The ring. One more card. And my gnomes. They were toys. I had no one else. To play with.',
    ],
  },
]
