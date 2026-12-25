import type { Guardian } from './types.ts'

/** Those who hold the passes: five between neighboring colors, and three on the ways to the Colorless middle. */
export const PASSES: Guardian[] = [
  { key: 'quibble', look: 'quibble', name: 'Ferdinand Quibble', title: 'Deputy Underclerk of the Upper Pass', colors: [0, 1], home: 'pass',
    lines: {
      greet: [
        'Next! ...Ah. You are next. You have been next since Tuesday.',
        'This pass is open from nine until nine. You\u2019ve just missed it.',
        'Reason for travel? \u201cAdventure\u201d isn\u2019t on the form. I\u2019ll put \u201clost.\u201d'],
      begin: ['Very well. I shall defeat you in triplicate.', 'Please shuffle legibly.'],
      win: ['Denied. You may appeal, of course. I also hear the appeals.', 'There. Stamped, filed and flattened.'],
      lose: [
        'Oh dear. There\u2019s no form for this.',
        'Eleven years, and I\u2019d never once used the other stamp. It says \u201cyes.\u201d',
        'You\u2019d better go through before someone asks me what I did.'],
      after: ['You again. Go on through. I\u2019ve put you down as weather.', 'I stamped a leaf \u201cyes\u201d this morning. I don\u2019t know what\u2019s happening to me.'] },
    cheat: [
      'I\u2019ll be holding one card extra. It\u2019s only a carbon copy.',
      'One extra card and five extra life. It\u2019s all in the budget. I wrote the budget.',
      'An extra card, a land, and a fee of one mana on every spell. Mine too. I\u2019m not a monster.'] },

  { key: 'percival', look: 'percival', name: 'Percival Smalls', title: 'The Dread of the Narrows', colors: [1, 2], home: 'pass',
    lines: {
      greet: [
        'Tremble! No, not at me. Up. Behind me. There. Now tremble.',
        'I am Percival Smalls. This is my shadow, Gregory. He does the looming.',
        'Gregory says hello. He\u2019d like to know whether you\u2019re a screamer or a fainter.'],
      begin: ['Gregory! LOOM!', 'I\u2019ll play the cards. Gregory will breathe on your neck.'],
      win: ['Ha! We\u2019re telling everyone you were bigger.', 'Gregory says well played. I say run along.'],
      lose: [
        'He\u2019s waving you through! Gregory! Whose side are you on? You\u2019re attached to me!',
        'It\u2019s the time of day. I\u2019m half the newt at noon.',
        'Fine. Pass. But walk around him. He\u2019s ticklish.'],
      after: ['Gregory\u2019s been asking after you. He never asks after me.', 'Mind the shadow. No, he\u2019s off duty. He just likes it there.'] },
    cheat: [
      'Gregory\u2019s cousin is already at the table. He came in under the door.',
      'We\u2019ve brought a shade. It was Gregory\u2019s turn to choose the pet.',
      'One marauder out already, one card extra, and five more life. Gregory counted them. He has no fingers.'] },

  { key: 'brimble', look: 'brimble', name: 'Chef Brimble', title: 'Three Stars, All of Them Falling', colors: [2, 3], home: 'pass',
    lines: {
      greet: [
        'Table for one? You\u2019re in luck! I have one table, and nobody\u2019s ever come back to it.',
        'Today\u2019s special is the soup. Yesterday\u2019s special was also this soup.',
        'You smell something burning? Thank you! It\u2019s been on since spring.'],
      begin: ['Order up! It\u2019s you. You\u2019re the order.', 'How would you like your duel? I only do well done.'],
      win: ['My compliments to me!', 'You were a little tough, but I\u2019ve served worse. I\u2019ve served much worse.'],
      lose: [
        'Rare! Thirty years I\u2019ve never served anything rare, and you pull one out of a deck!',
        'Beaten! Whisked! Folded in gently! I\u2019ll need a moment.',
        'Take the pass. Take a napkin. Take some soup. Please, somebody take the soup.'],
      after: ['My favorite customer! My customer.', 'The soup\u2019s been asking about you. That\u2019s new.'] },
    cheat: [
      'Mind the table, it\u2019s hot. It burns each of us for one on our own turn. I stopped noticing.',
      'I begin with a land and a card extra. A good kitchen does its chopping the night before.',
      'House rule: all damage is doubled, on both plates. And I\u2019ve eaten twice, so I have ten extra life.'] },

  { key: 'nana', look: 'nana', name: 'Nana Thunderhoof', title: 'Grandmother of Forty Large Children', colors: [3, 4], home: 'pass',
    lines: {
      greet: [
        'Oh, you\u2019re skin and bone! Sit down, dear. No, not there. That\u2019s a grandchild.',
        'You came all this way in those shoes? Who let you out in those shoes?',
        'Nobody goes through without a scarf. This one\u2019s nearly done. It\u2019s four hundred yards long.'],
      begin: ['Children! We have company! Wipe your hooves!', 'They only want to play, dear. Keep your arms in.'],
      win: ['There, there. They do that to everyone they like.', 'Up you get, dear. You\u2019re only flat on the one side.'],
      lose: [
        'Well! You\u2019ve tired them all out. Do you know how long I\u2019ve been trying?',
        'Oh, well played, dear! I\u2019m putting your drawing on the big rock.',
        'Off you go, then. It\u2019s cold on the other side. Everywhere\u2019s cold that isn\u2019t next to me.'],
      after: ['There you are! You\u2019ve grown. Or the scarf has.', 'The children keep asking when you\u2019ll be back. One of them still has your shoe.'] },
    cheat: [
      'I\u2019ve put a land down already, dear. My knees won\u2019t wait.',
      'In my house everyone has second helpings. Every land gives one mana more. You too, dear. Eat.',
      'I\u2019ve a land out already, and nobody sits still in my house. Everything comes in at a gallop.'] },

  { key: 'oswin', look: 'oswin', name: 'Sir Oswin Overgrown', title: 'Knight of the Long Wait', colors: [4, 0], home: 'pass',
    lines: {
      greet: [
        'Halt! Who goes... who went... there was somebody here. Was that this spring?',
        'I swore to hold this pass until relieved. My relief is four hundred years late.',
        'Speak softly, friend. There are eggs in my helmet.'],
      begin: ['I shall draw my sword. It\u2019s in the ivy somewhere. Do start without me.', 'Have at you! Presently.'],
      win: ['Victory! Somebody tell the king. Is there still a king?', 'Ha! My first since that oak was an acorn. He saw it. He won\u2019t say anything.'],
      lose: [
        'Relieved at last! I may sit down. ...I don\u2019t remember how.',
        'Well struck. You\u2019ve some of my moss on your sleeve. He answers to Leonard.',
        'Pass, friend. Keep to my left side, if you would. My right is in bloom.'],
      after: ['The wren says you\u2019re late. She\u2019s said it to everyone since the king.', 'I\u2019m free to go anywhere in the world now. I thought I\u2019d start with here.'] },
    cheat: [
      'The bird was in play before you were born. I won\u2019t be the one to ask her to move.',
      'I\u2019ve taken root, so I have a land already. And five more life. It\u2019s mostly moss.',
      'A bird, a wall of roots, and ten more life. I\u2019ve had four hundred years to settle in.'] },

  { key: 'lintel', look: 'lintel', name: 'Lintel', title: 'The Door in the Way', colors: [0], home: 'pass',
    lines: {
      greet: [
        'Knock, knock. ...You\u2019re meant to say something. I\u2019ve waited three hundred years.',
        'Everyone goes through me. Nobody ever asks what I\u2019m going through.',
        'I\u2019m not locked. I\u2019m just not open to people right now.'],
      begin: ['When one door closes, it\u2019s me. Every time, it\u2019s me.', 'Wipe your feet and draw your cards.'],
      win: ['SLAM! Oh, I\u2019ve been saving that.', 'Do try again. I\u2019ll be here. It\u2019s the one thing I\u2019m good at.'],
      lose: [
        'Unhinged! My mother warned me it would happen.',
        'Go on, then. Through. Like everyone.',
        'Before you go, would you oil the left one? No? No. Nobody does.'],
      after: ['You came back! Nobody comes back. They find another door. A younger one.', 'Knock, knock. ...Oh, take your time. I love this part.'] },
    cheat: [
      'I begin with five extra life. I\u2019m oak, and under that iron, and under that more oak.',
      'My cousin the Walking Wall has stepped out already, and I\u2019ve five more life. We\u2019re a thick family.',
      'The portcullis is down. Room for two creatures; the rest wait outside. And I\u2019ve a land out and a card more.'] },

  { key: 'ottoline', look: 'ottoline', name: 'Ottoline Oddment', title: 'Curator of Nearly Everything', colors: [1], home: 'pass',
    lines: {
      greet: [
        'Don\u2019t move! ...Oh, you moved. Pity. I had you down as a statue.',
        'I have one of everything. One spoon, one left boot, one king, somewhere near the bottom.',
        'You\u2019re not in the catalog! How thrilling. How do you feel about shelves?'],
      begin: ['I never keep doubles. I\u2019ve brought one of each, and I\u2019ll be having one of yours.', 'Careful with the corners! Yours, I mean. They may be mine shortly.'],
      win: ['Lovely. I\u2019ll write you a little label.', 'One defeat, hardly used. I\u2019ll put it with the others.'],
      lose: [
        'A defeat! I didn\u2019t have one of those. Don\u2019t touch it, I want to press it flat.',
        'You collect too, don\u2019t you? You looked at the cabinet before you looked at me.',
        'Go through, go through. And if you should see a right boot, think of me.'],
      after: ['You\u2019re in the catalog now. Under \u201cmiscellaneous, loud.\u201d', 'I found the right boot, and I felt nothing. I\u2019m starting on hats.'] },
    cheat: [
      'I\u2019ll be holding one card more than you. I can\u2019t help it. I saw it and I had to have it.',
      'A card more for me, and we each draw an extra one every turn. There\u2019s a mine in here. It howls.',
      'Two extra cards, a land, and the Icy Manipulator off my top shelf. It was only getting dusty.'] },

  { key: 'gormagog', look: 'gormagog', name: 'Gormagog the Unstoppable', title: 'Nine Inches Tall, Not Counting the Key', colors: [3], home: 'pass',
    lines: {
      greet: [
        'DOWN HERE, WORM! No. Lower. There. Now look UP at me!',
        'I am GORMAGOG! Cities have fallen before me! I got there after, but they FELL!',
        'HALT, or be trampled! Slowly! Over the course of an afternoon!'],
      begin: ['BEHOLD MY WRATH! ...One moment. Would you mind? The key. I can\u2019t reach it.', 'THE EARTH SHAKES! That was a cart. But IMAGINE it was me!'],
      win: ['CRUSHED! Now lift me up, so that I can look down on you!', 'Bring me your TALLEST friend! I\u2019m not tired! I\u2019m TICKING!'],
      lose: [
        'Impossible! I am unstopp... tick... unst... tick...',
        'This is not defeat! I have wound down! It\u2019s MECHANICAL!',
        'Go, then! But you\u2019ll hear my footsteps in your dreams! They go tik, tik, tik!'],
      after: ['You may pass, worm. And while you\u2019re here. The key. Three turns, please.', 'I LET you win! Ask anyone! Ask the beetle!'] },
    cheat: [
      'MY AIR FORCE is already in the sky! BOTH of it!',
      'MY AIR FORCE is out already, and it has a NEW ONE! The old one is very proud!',
      'A JUGGERNAUT is out already! It\u2019s BIGGER THAN ME! EVERYTHING is! That\u2019s why I have it!'] },
]
