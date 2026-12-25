import { Ground, type Site, tileAt } from '../area.ts'
import type { Point } from '../path.ts'
import type { Sim } from '../sim.ts'
import { nooksOn } from '../systems/nooks.ts'
import type { Source, Told } from '../talk/sources.ts'
import type { Hide, Sign } from './hides.ts'
import { type NookKey, nookOf } from './lay.ts'
import { storyOf, townBy } from './stories.ts'

// What people have heard of the nooks and of what is hidden: what there is to notice, and never just where.

/** Of a nook nobody has told them the player has been to; and of one that they have. */
const NOOKS: Record<NookKey, readonly [readonly string[], readonly string[]]> = {
  statues: [
    ['There is an old garden {way}, with four statues in it. Or three. It depends on when you count.', 'My aunt sat down in the walled garden {way} with her back to the statues. She doesn’t sit with her back to anything now.', 'Somebody still cuts the hedge in that garden {way}. Nobody has ever seen who.'],
    ['You found the garden with the stone gardeners? Did you turn round? You’re supposed to turn round.', 'Those statues {way}: don’t stare at them. They’re shy, and they have work to do.'],
  ],
  letters: [
    ['There is an island {way} that is all beach and one mailbox. The mail does get there. That’s the trouble.', 'If a letter goes astray here, it goes to the smallest island, {way}. You get there from stone to stone.', 'A gull has been bringing back our letters. It sits on a mailbox, out in the water {way}.'],
    ['So you’ve been to the smallest island. Was there anything for me?', 'You read the letter in that mailbox, didn’t you. Everybody does. Nobody delivers it.'],
  ],
  crabs: [
    ['There is a wreck in a cove {way}. My good teapot was on board, and I hear it has been seen walking.', 'Ring the bell on that boat {way} and see who comes on deck.', 'About ten, when the tide is out, there is something on a chain in the cove {way}. I don’t swim.'],
    ['You have met the crabs, then. The one in the teapot is the captain.', 'Low tide is at ten, in that cove. Morning and evening. I only mention it.'],
  ],
  moonpool: [
    ['Have you ever wondered where the moon is all day? There is a stair in the reeds {way}, and that’s all I’m saying.', 'Steps go down into the ground {way}. It is light down there, and it shouldn’t be.', 'Somebody fishing at noon {way} says the moon was in the ground. We’ve taken away the bottle.'],
    ['You have been down the stair in the reeds. Was it in? It’s only in by day.', 'I don’t go down to that pool any more. I touched it once, and it sighed.'],
  ],
  grotto: [
    ['There’s a waterfall {way} that comes down in front of nothing at all. Water doesn’t do that without a reason.', 'My boy walked into the waterfall {way}, and came out an hour later, dry, and very quiet.', 'There are glowworms {way}, behind the water. You have to hold still for them, and I never could.'],
    ['Behind the curtain, was it dark? Then you didn’t keep still.', 'The worms in that grotto point at something, they say. I sneezed.'],
  ],
  hollow: [
    ['I lost a glove last winter. Then I heard of an oak {way} with a doorbell, and I have half a mind to go and ask.', 'One of the oaks {way} has a chimney. You’ll smell the kettle before you see it.', 'Nothing is ever really lost here. It is in a tree {way}, with a label on.'],
    ['You were at the tree with the doorbell! Did you see a left boot? Brown?', 'They have my umbrella in that oak. I know. It’s the wrong umbrella.'],
  ],
  tinman: [
    ['There is a tin man {way} with a garden of his own. It’s the only garden for miles, and I wouldn’t call it large.', 'Something {way} goes squeak, squeak, drip, all day. It’s flowers.', 'Whoever made him is long gone. He still waters the bed, {way}.'],
    ['The tin man {way} lifted his lid to me. I didn’t know where to look.', 'Is it still coming along, the last flower bed? There’s another one up every other day.'],
  ],
  whale: [
    ['When the wind is right you can hear the bones, {way}. Seven notes. It was a whale.', 'Walk through the ribs {way}, from one end to the other, and it plays. By night I wouldn’t.', 'There’s a whale out on the flats {way}, and the sea has been gone for longer than the town has been here.'],
    ['You walked through the whale. Everybody does it once, and then they do it slowly.', 'At night, all seven ribs in a row: my grandmother did it, and she never would say what came.'],
  ],
  picnic: [
    ['There’s a picnic laid {way}, among the birches. It’s been laid for years. Nobody likes to clear it away.', 'Somebody bakes a new cake for that picnic {way}. I’m not saying who, and it isn’t me.', 'Four plates in a ring of birches {way}, and it’s still somebody’s turn.'],
    ['You sat down at the picnic? And whose turn was it? Oh dear. Still?', 'I took a biscuit from that cloth once. I brought two back.'],
  ],
  camp: [
    ['There is a camp {way} where the soup is always hot. I’ve never met the cook.', 'You’ll see a light in a tent {way}, and somebody reading. Go and say hello, and tell me what happens.', 'If you smell onions {way}, that’s the camp. They want to be alone. They leave the pot on for company.'],
    ['Nobody was in, at the camp? No. They’ll have seen you coming. They always do.', 'Whoever has that tent {way} walks about with no boots on. The boots are by the fire.'],
  ],
}

/** Of a cache, by what there is to notice about it; {who} is whoever hid it, as those say who have seen them at it. */
const SIGNS: Record<Exclude<Sign, 'nook'>, readonly string[]> = {
  stone: ['All the stones {way} are gray, but for one. It isn’t from there. Somebody put it there.', 'I saw {who} {way} once, painting a stone blue. I didn’t ask.', 'A blue stone, {way}. My uncle says it is an egg. My uncle has sat on it.'],
  drift: ['The sea doesn’t lay two bits of wood crosswise. Not that neatly. Look along the beach {way}.', '{who} came back from the beach {way} with sand up to the elbows, and no fish.', 'There’s an X on the sand {way}. It’s only driftwood. That’s what I’d say, too.'],
  heart: ['There is a heart cut into a tree {way}. Two letters in it, and neither of them is mine.', '{who} goes and stands by a tree now and then, {way}. There’s a heart cut in it.', 'Trees with a heart in them are hollow more often than you’d think. There is one {way}.'],
  prints: ['There are footprints {way} that just stop. No, nobody came back. I looked.', 'Somebody walked out into the open {way}, and the tracks end. Either they flew, or they were digging.', '{who} went for a walk {way}, and the footprints are still there. They only go half of the way.'],
  birds: ['Birds have been going round and round {way} for days, over nothing at all.', 'Something {way} shines, and the crows can’t leave it alone and can’t get it out.', 'If you see birds going in a ring {way}, look down and not up.'],
  glint: ['There is something in the shallows {way}. It winks when the sun is on it.', '{who} dropped something in the water {way}, and looked both ways first.', 'It isn’t a fish, {way}. Fish don’t stay in one place and glitter.'],
  cairn: ['Somebody has piled up stones on a ledge {way}, and the top one won’t lie still.', 'There’s a little tower of stones {way}. It rocks, and there’s no wind. I didn’t stay.', '{who} can’t pass a pile of stones without putting one on top. There’s one {way} that’s not quite right.'],
  burrow: ['There’s a rabbit {way} that keeps coming up, and it looks put out, as if somebody had left something in its hall.', 'The burrow {way} has a corner of something sticking out of it. Rabbits don’t play cards. I think.', '{who} was lying on their front {way}, with one arm down a rabbit hole. We said good evening.'],
}

const of = new WeakMap<Site[], { hides: readonly Hide[]; by: Map<number, Hide[]> }>()
/** What is hidden nearer to each town than to any other. */
function about(sim: Sim, town: number): Hide[] {
  const { hides } = nooksOn(sim)
  let all = of.get(sim.world.sites)
  if (all?.hides !== hides) {
    all = { hides, by: new Map() }
    for (const h of hides) { const t = townBy(sim.world, h); if (t) all.by.set(t.id, [...(all.by.get(t.id) ?? []), h]) }
    of.set(sim.world.sites, all)
  }
  return all!.by.get(town) ?? []
}

/** What somebody has heard of nooks and hiding places about their town (talk/sources.ts). */
export const hidden: Source = (sim, soul) => {
  const n = nooksOn(sim), told: Told[] = []
  for (const s of sim.world.sites) {
    if (s.kind !== 'nook' || townBy(sim.world, s)?.id !== soul.town.id) continue
    const { key } = nookOf(s), been = n.found.has(key)
    told.push({ key: `nook/${key}/${been ? 'been' : 'heard'}`, says: [...NOOKS[key][been ? 1 : 0]], at: { x: s.x, y: s.y }, weight: been ? 45 : 62 })
  }
  for (const h of about(sim, soul.town.id)) {
    if (h.sign === 'nook' || h.since > sim.released || n.taken.has(h.id)) continue
    const who = storyOf(sim.world, h, n.hides)?.who, mine = !who || who.id === soul.id
    // Whoever hid it says nothing; and nobody tells it of somebody they don't know.
    if (who && mine) continue
    told.push({ key: `cache/${h.id}`, says: SIGNS[h.sign].filter(s => who || !s.includes('{who}')).map(s => s.replace('{who}', who?.name ?? '')), at: { x: h.x, y: h.y }, weight: h.since && h.since === sim.released ? 60 : 50 })
  }
  return told
}

/** A spot to dig a step or two from something hidden, so far from another spot, for a torn map to lead to; or null. */
export function besideHide(sim: Sim, from: Point, least: number, most: number): Point | null {
  const a = sim.world, cell = a.cell?.[tileAt(a, from.x, from.y)], off = (h: Hide) => Math.hypot(h.x - from.x, h.y - from.y)
  for (const h of nooksOn(sim).left(sim).filter(h => h.sign !== 'nook' && h.sign !== 'glint' && a.cell?.[tileAt(a, h.x, h.y)] === cell && off(h) > least && off(h) < most).sort((p, q) => off(p) - off(q)))
    for (const [u, v] of [[3, 1], [-3, 1], [2, 2], [-2, 2], [0, 3]]) {
      const x = Math.floor(h.x) + u, y = Math.floor(h.y) + v, k = y * a.w + x
      if (!a.blocked[k] && !a.hurdle[k] && a.level[k] && sim.reached[k] && a.ground[k] === Ground.Natural) return { x: x + 0.5, y: y + 0.5 }
    }
  return null
}
