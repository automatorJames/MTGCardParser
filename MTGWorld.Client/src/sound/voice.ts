import { personOf } from '../world/talk/who.ts'

/** How high somebody speaks: where the voices of their kind begin, and how far they go. A man's are low, and lower with the years; one who is young or a woman speaks higher; and who isn't human may sound like anything. */
export function voiceOf({ look, variant, id }: { look: string; variant: number; id: number }): number {
  const is = personOf(look, variant), [from, more] = !is ? [210, 260] : is.sex === 'f' ? [290, 110] : is.age === 'teen' ? [250, 100] : is.age === 'old' ? [165, 50] : [175, 85]
  return from + (((variant % 1e5) * 73 + id * 31) % more)
}
