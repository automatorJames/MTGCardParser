import type { Sim } from '../sim.ts'
import { passersOn } from '../systems/passers.ts'
import { smashOn } from '../systems/smash.ts'
import type { Source, Told } from '../talk/sources.ts'
import { BY_THE_WAY, PASSERS } from './passing.ts'
import type { SmashKind } from './things.ts'

// What the townsfolk say of the things to break, and of those who pass by: of the ones near them that are there, of what the player
// has done to them, and of what has been seen. Somebody who hasn't been told of a bird can still have a cousin who saw one.

/** broken: what is said when the player has been at them. there: while they stand. */
const SAID: Record<SmashKind, { broken: string[]; there: string[] }> = {
  crate: { broken: ['Somebody opened the crates {way}. With no regard for which side was up.', 'So that’s where my delivery went. It’s all over the ground {way}!'], there: ['There are crates {way} that nobody has come for. I’m not saying anything. I’m only saying where.', 'A cart lost some crates {way}. It never came back for them.'] },
  barrel: { broken: ['A barrel went by {way}, with nobody after it. I took my hat off to it.', 'Was that your barrel, {way}? It had a good roll in it.'], there: ['The barrels {way} are empty. They roll beautifully, I’m told.', 'Mind the barrels {way}. They only need a push.'] },
  pumpkin: { broken: ['Somebody has been at the pumpkins {way}. I’d wipe my boots, if I were you.', 'There’s soup all over the field {way}. No bowls, just soup.'], there: ['Good pumpkins this year, {way}. One of them looks like my uncle.', 'Somebody carves faces into the pumpkins {way}. We all think it’s somebody else.'] },
  pot: { broken: ['Those pots {way} were a hundred years old. Were.', 'Somebody broke the old pots {way}. They held up well until then.'], there: ['The old pots {way} have stood there since before the town. Do be careful.', 'I put my ear to one of the pots {way}. Somebody told me to mind my own business.'] },
  puffball: { broken: ['There was a cloud {way}, and I’ve been sneezing since. You wouldn’t know anything about it?', 'The whole ring went off {way}! I heard it from here, one after the other.'], there: ['There’s a ring of puffballs {way}. If one goes, they all go.', 'Don’t step into the ring of puffballs {way}. Or do, but hold your nose.'] },
  chime: { broken: ['It’s been quiet {way}, since somebody cracked the singing stone.', 'One of the singing stones {way} is gone. The tune has a hole in it now.'], there: ['The stones {way} each have a note. Hit them gently, and they’ll give you a tune.', 'I propose to everybody by the singing stones {way}. The stones are always kind about it.'] },
  snowman: { broken: ['Somebody knocked down the snowman {way}. He’d nearly made it to winter.', 'All that’s left {way} is a hat and a carrot. He was a good listener.'], there: ['There’s a snowman {way}, in the middle of all that heat. Nobody has told him.', 'My hat’s on the snowman {way}. He needed it more.'] },
  egg: { broken: ['Something ran by {way}, ticking, and then it wasn’t ticking.', 'You let the clockwork out, {way}. It only ever wanted to run.'], there: ['There’s an egg {way} that ticks. I wouldn’t knock on it. I did, and it left.', 'I heard ticking {way}. It wasn’t a clock, it was an egg.'] },
  hive: { broken: ['Somebody brought down the beehive {way}. You smell of honey. I’m only saying.', 'The bees are angry {way}. If they come for you, go and stand in water.'], there: ['There’s a beehive in the oak {way}. Best honey in the land, worst neighbors.', 'Bees can’t follow you into water. Remember that, if you go to the oak {way}.'] },
}
const NEAR = 62

/** For the townsfolk (world/talk/sources.ts). */
export const marvels: Source = (sim: Sim, soul): Told[] => {
  const said: Told[] = [], smash = smashOn(sim), pass = passersOn(sim), { town } = soul, far = (o: { x: number; y: number }) => Math.hypot(o.x - town.x, o.y - town.y)
  for (const b of smash.lately) if (sim.time - b.time < 1800 && far(b) < NEAR) said.push({ key: `smashed/${b.kind}/${Math.floor(b.x)}`, says: SAID[b.kind].broken, at: { x: b.x, y: b.y }, weight: 74 })
  // The nearest two there are of the scenes about the town.
  const scenes = new Map<number, (typeof smash.things)[number]>()
  for (const t of smash.things) if (t.gone === null && !t.going && far(t) < NEAR && !scenes.has(t.scene)) scenes.set(t.scene, t)
  for (const t of [...scenes.values()].sort((a, b) => far(a) - far(b)).slice(0, 2)) said.push({ key: `stands/${t.scene}`, says: SAID[t.kind].there, at: { x: t.hx, y: t.hy }, weight: 42 })
  for (const key of PASSERS) {
    const was = pass.seen[key], on = pass.last[key], of = BY_THE_WAY[key]
    if (was && on !== undefined && sim.day - on < 3) { if (far(was) < NEAR * 1.6) said.push({ key: `passer/${key}/${on}`, says: of.shared, at: { x: was.x, y: was.y }, weight: key === 'bird' ? 90 : 80 }) }
    else if (!was) said.push({ key: `rumor/${key}`, says: of.rumor, weight: key === 'bird' ? 36 : 26 })
  }
  return said
}
