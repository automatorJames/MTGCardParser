import type { Guardian } from './types.ts'

/**
 * Those who lodge in the keeps, one to each: somebody its lord doesn't care to speak of, in a room off the way, with a trove behind
 * them. They play as the lords do, and cheat worse. Whoever is beaten packs up and is gone for good. What they play is the server's (Guardians/Lodgers.cs).
 */
export const LODGERS: Guardian[] = [
  // A stout owl in a nightcap, with a lantern in one claw and a candle snuffer as long as a halberd. She works nights, and nobody has thanked her.
  {
    key: 'vesper', look: 'vesper', name: 'Vesper', title: 'Who Takes the Sun Down', colors: [0], home: 'lodging',
    lines: {
      greet: ['The Marshal raises the sun, does he? And who do you think puts it away again?', 'Shh. I have only just got the whole sky quiet.', 'You are up late. Or early. I have never been told which one I am.'],
      begin: ['Lights out. No talking. Draw seven.', 'I can see in the dark, and you cannot. Shall we begin?'],
      win: ['Good night. No, that was not a greeting.', 'There. Tucked in. Sleep it off outside, please.'],
      lose: ['Oh, take it. Take all of it. I only kept it shiny because nobody else would.', 'I am handing in my snuffer. Let HIM find out who takes the sun down.'],
      after: ['Good night.'],
    },
    cheat: [
      'It is dark in here, and I have dug a moat. Whoever cannot fly will fall into it, so they had better not attack. My own? Oh, mine all fly.',
      'The moat is still there: nobody attacks but those who fly. And I have a nightlight in my tower, which does me good every evening.',
      'You know about the moat by now: only those who fly may attack. I have also had a very good day\u2019s sleep, and it shows on mine.',
    ],
  },
  // One enormous tentacle, standing on its own, in a judge's wig with a gavel in its curl. The other eight say they have never met it.
  {
    key: 'ninth', look: 'ninth', name: 'The Ninth Arm', title: 'Who Was Not Counted', colors: [1], home: 'lodging',
    lines: {
      greet: ['The other eight took a vote on whether I exist. I lost, eight to nothing.', 'Madam Quorum has eight arms. Ask her. Ask her slowly, and watch her face.', 'I second that. Whatever it was. I am always the second.'],
      begin: ['The chair recognizes the Ninth Arm. AT LAST.', 'All in favor of taking your things? One. Carried.'],
      win: ['Motion carried, one to nothing. The visitor will be shown out.', 'Order! Order. I have waited years to say that.'],
      lose: ['I demand a recount! There is only one of me. It will not take long.', 'Tell the other eight that I left. They will say \u201cWho?\u201d They always say \u201cWho?\u201d'],
      after: ['Recount.'],
    },
    cheat: [
      'I have been helping myself. There is an old man of the sea with me already, and what he likes the look of comes to live with us.',
      'I have a hand in everything, so I hold a good many cards. And the old man of the sea is here again. He likes your creatures.',
      'I hold a great many cards for somebody with one arm. The old man of the sea has come too, and he has his eye on your creatures.',
    ],
  },
  // A tall thin vulture in a doctor's black coat and brass spectacles, with a satchel of rattling jars. The patient died before he was called.
  {
    key: 'lint', look: 'lint', name: 'Doctor Lint', title: 'Physician to a King Who Is Never Ill', colors: [2], home: 'lodging',
    lines: {
      greet: ['The King is in perfect health. I signed the paper myself, when I still had a patient.', 'Say \u201caah\u201d. Mm. As I feared. You have a pulse.', 'I told His Majesty to take it easy. That was a hundred years ago. He has not moved much since.'],
      begin: ['This will hurt. I say so to everyone, and I have not been wrong.', 'One card, three times a day. Let us see how you bear it.'],
      win: ['Time of defeat: just now. Next!', 'You should have come to me sooner. Then it would have been over sooner.'],
      lose: ['A full recovery? In MY practice? I shall never live it down.', 'I am leaving medicine. Take the jars, take the jewels. Do not take the green one.'],
      after: ['Next!'],
    },
    cheat: [
      'I have prescribed you something. Every card that you draw costs you 1 life. There are no side effects, only that one effect.',
      'The same prescription: every card that you draw costs you 1 life. I have also taken my own medicine, and feel very lively.',
      'The dose stands: 1 life for every card that you draw. And you are to rest: if your hand is nearly empty, the rack will see to you.',
    ],
  },
  // A small round ball of white-hot fury with two stubby horns and a slammed door's worth of noise. The Duchess lost it years ago and told nobody.
  {
    key: 'temper', look: 'temper', name: 'The Temper', title: 'Which the Grand Duchess Lost', colors: [3], home: 'lodging',
    lines: {
      greet: ['SHE SAYS SHE IS CALM! OF COURSE SHE IS CALM! I AM DOWN HERE!', 'WHO SHUT THAT DOOR? WAS IT YOU? I HEARD IT SHUT!', 'DO YOU KNOW HOW LONG I HAVE BEEN COUNTING TO TEN?'],
      begin: ['RIGHT! THAT IS IT! THAT IS ABSOLUTELY IT!', 'NO WAITING! NO TURNS! ALL RIGHT, TURNS! BUT FAST ONES!'],
      win: ['HA! AND STAY OUT! AND SHUT THE DOOR! NOT LIKE THAT!', 'I FEEL MUCH BETTER! NO I DO NOT!'],
      lose: ['I\u2026 huh. That is odd. It has all gone out of me. Is this what she feels like all day?', 'I think I will go for a walk. A nice, slow walk. Tell her that she can keep the door shut.'],
      after: ['I am quite all right, thank you.'],
    },
    cheat: [
      'NOBODY WAITS IN HERE! EVERY CREATURE ATTACKS AS SOON AS IT COMES! MINE HIT HARDER! I HAVE A LAND OUT ALREADY! BECAUSE I AM ANGRY!',
      'NO WAITING! ALL CREATURES HAVE HASTE! MINE HIT HARDER WHEN THEY ATTACK! I DID NOT WAIT FOR MY LANDS EITHER!',
      'STILL NO WAITING! ALL CREATURES HAVE HASTE! MINE HIT HARDER! AND IF YOU THINK I AM GOING TO COUNT MY LANDS FOR YOU, I AM NOT!',
    ],
  },
  // A very broad beaver in the King's spare crown, which is made of chips. He is only looking after the throne, and is through one leg of it.
  {
    key: 'gnaw', look: 'gnaw', name: 'Regent Gnaw', title: 'Only Minding the Throne', colors: [4], home: 'lodging',
    lines: {
      greet: ['Quercus will be King in four hundred years. Until then somebody has to sit on things.', 'It is a lovely throne. Oak. I would know. I have had a leg of it.', 'I am the Regent. It means that I may, and that nobody has said that I may not.'],
      begin: ['Let us see what you are made of. If it is wood, I should warn you\u2026', 'By the power very nearly vested in me!'],
      win: ['Timber! That is what one says. Timber.', 'The Regency stands. The chair does not, quite. Mind the splinters.'],
      lose: ['Well, that is me abdicated. Do not tell Quercus about the table. Or the doors. Or the stairs.', 'I shall go back to the river. It never once asked me to sign anything.'],
      after: ['Timber!'],
    },
    cheat: [
      'I have been busy. There are two lands out on my side already, and yours will not last. I have started on a few of them with my eyes.',
      'I have two lands out and a very good dam. As for your lands: I am peckish, and I say so openly.',
      'Two lands out, a dam in front of them, and the whole wood grows for me. I shall also be nibbling at yours.',
    ],
  },
  // A bright brass bird the size of a cart, on a spring, which comes out of a wall that is far too quiet, and cannot help itself.
  {
    key: 'cuckoo', look: 'cuckoo', name: 'Cuckoo', title: 'The Only Noise in the House', colors: [], home: 'lodging',
    lines: {
      greet: ['Cuck\u2014 oh, thank goodness, a visitor. He has me oiled so that I cannot be heard. CUCKOO! There.', 'Rex Tacet was wound once. I am wound every day. It is why I am like this!', 'It is one o\u2019clock! It is always one o\u2019clock! I only know the one!'],
      begin: ['It is time! It is TIME! I have waited all day to say that!', 'Cuckoo! That means begin!'],
      win: ['Time is up! I do love saying that. TIME IS UP!', 'Cuckoo! That one means goodbye!'],
      lose: ['My spring has gone. Listen. No, listen! It is so quiet. Oh, I do not like it at all.', 'I shall fly south. Which way is south? I have only ever been out and in.'],
      after: ['Cuckoo.'],
    },
    cheat: [
      'I laid something in here before you came! It is a hive, and it hatches wasps. And I have a ring, for the mana. Finders, keepers!',
      'The hive is hatching already, and I have a ring and a vault for the mana. I found them in other people\u2019s nests!',
      'The hive is humming, and I have a ring and a vault for the mana. All of it was in other people\u2019s nests. Cuckoo!',
    ],
  },
]
