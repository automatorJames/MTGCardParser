import type { Sim } from './sim.ts'

/** The Inn, the Chapel, but No Questions, which is a name. */
const the = (name: string) => (name === 'Your Shop' ? 'your shop' : /^The |(House|Hall|Smithy|Chapel|Cottage|Shop)$/.test(name) ? `the ${name.replace(/^The /, '')}` : name)

/** What the button that leaves a place says, or null out in the world: one leaves a town or a house, and climbs out of a hole in the ground, or of a painting, which goes by its bare name. */
export function leaving(sim: Sim): string | null {
  const { area } = sim, by = sim.trail.at(-1)?.by
  if (area.kind === 'world') return null
  if (area.kind === 'town') return `Leave ${area.name}`
  if (area.kind === 'room') return `Leave ${the(area.name)}`
  if (area.plan?.startsWith('painted')) return `Climb out of ${area.name}`
  // The Belfry Below, but Fort Pardon.
  return `${by?.kind === 'dungeon' ? 'Climb out of' : 'Leave'} ${area.name.replace(/^The /, 'the ')}`
}
