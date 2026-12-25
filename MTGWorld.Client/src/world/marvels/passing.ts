// Those who pass by once in a long while, and what is written in the book of each when it is first seen.

export const PASSERS = ['bird', 'stag', 'dragon', 'snails', 'plane', 'whale', 'wisp', 'balloon'] as const
export type PasserKey = (typeof PASSERS)[number]
/** name is what it is called in the middle of a sentence. line is for the book, and rumor what is said of it by people whom the player hasn't told yet: all of it is so. */
export const BY_THE_WAY: Record<PasserKey, { title: string; name: string; line: string; rumor: string[]; shared: string[] }> = {
  bird: {
    title: 'The Bird of Paradise', name: 'a bird of paradise', line: 'Its shadow came first. It has a feather for every color there is, and all of them were in its tail.',
    rumor: ['If a shadow goes over you with a long tail to it, look up. And then follow it.', 'There’s a bird with all five colors in its tail. It sits for those who stand still.'],
    shared: ['You saw it as well, didn’t you? The bird, {way}. All five colors!', 'It went right over {way}. I’ve told everybody, and nobody believes me but you.', 'My soup got cold over that bird {way}. It was worth it.'],
  },
  stag: {
    title: 'The Stag with Candles', name: 'a stag with candles in its antlers', line: 'It walked between the trees as if it carried them to somebody. When it ran, they went out one by one.',
    rumor: ['Lights in the woods at night? If they walk, it’s the stag. Don’t run at it, or it blows out.', 'Somebody must light those candles on the stag every evening. It isn’t me.'],
    shared: ['Then it wasn’t only me who saw the stag {way}. Eight candles, I counted.', 'You saw the stag {way}? I left some wax out for it.'],
  },
  dragon: {
    title: 'A Very Small Dragon', name: 'a very small dragon asleep on one coin', line: 'It was asleep on its hoard. Its hoard is one coin.',
    rumor: ['There’s a dragon up in the red hills no bigger than a cat. It has one coin, and it counts it.', 'If you meet the very small dragon, walk softly. It took it years to save that up.'],
    shared: ['You’ve seen it {way}, the small dragon? Does it still have just the one coin?', 'I hear you met the dragon {way}. You were very brave.'],
  },
  snails: {
    title: 'The Caravan', name: 'a caravan of snails', line: 'Six of them, with luggage and a lantern. They have been on their way for some time.',
    rumor: ['You may have to wait for the snails some morning. They carry freight, and they had the road first.', 'I sent a parcel by snail. In my grandmother’s time.'],
    shared: ['The snails were {way}? Then my parcel is nearly here!', 'You met the caravan {way}, I hear. Did the last one still have the lantern?'],
  },
  plane: {
    title: 'A Letter by Air', name: 'a paper airplane', line: 'Somebody folded a letter and trusted the wind with it.',
    rumor: ['Some people here won’t pay for a stamp. They fold it and throw it off the roof.', 'If a paper airplane comes down near you, read it. It’s to somebody.'],
    shared: ['An airplane came down {way}? If it was about money, it wasn’t mine.', 'You read what was on that airplane {way}? So did everybody, before we threw it.'],
  },
  whale: {
    title: 'The Whale', name: 'a whale', line: 'It came up far out, sighed, and went down again. The sea was a while closing over it.',
    rumor: ['Stand on the shore of the blue lands long enough and the sea will sigh at you. That’s the whale.', 'The whale comes up to look at the coast. We think it’s the coast it comes for.'],
    shared: ['You saw it blow, {way}? That’s luck for a year, that is.', 'The whale was in {way}. I heard it from my bed.'],
  },
  wisp: {
    title: 'A Will-o’-the-Wisp', name: 'a will-o’-the-wisp', line: 'It waited whenever I was slow. It did want to show me something.',
    rumor: ['Never follow a light over the bog by night, my mother said. She found our well that way.', 'The little lights over the black lands wait for you. They only ever want to show you something.'],
    shared: ['You went after the light {way}? And came back! Good.', 'I saw it too, the light {way}. It waited for me, and I hadn’t my shoes on.'],
  },
  balloon: {
    title: 'The Balloon', name: 'a balloon with somebody in it', line: 'Somebody up there waved. I had never seen them before, and I waved back.',
    rumor: ['If a big round shadow goes over, wave. They’ve been up there since the spring fair.', 'There’s somebody in that balloon who waves at everyone. We don’t know how they come down.'],
    shared: ['The balloon was {way}! Did you wave? I waved.', 'They waved at you from the balloon {way}? They waved at me as well.'],
  },
}
/** What the five feathers are called, in the order of the colors. */
export const FEATHERS = ['White', 'Blue', 'Black', 'Red', 'Green'] as const
