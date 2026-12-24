import type { StackItemView, TargetView } from './types'

/** What the arrows start from: the stack item under the pointer, else the top of the stack (the last item). */
export const topOfStack = (stack: StackItemView[] | undefined, hovered: number | null): StackItemView | undefined =>
  stack?.find((x) => x.id === hovered) ?? stack?.[stack.length - 1]

/** What the arrows on the table point at now: a hovered log line's targets, else those of the stack's top (or hovered) item. */
export function pointedAt(stack: StackItemView[] | undefined, hovered: number | null, logLine: { objects?: number[] | null; targets?: TargetView[] | null } | null): TargetView[] {
  if (logLine?.targets?.length && logLine.objects?.[0] != null) return logLine.targets
  return topOfStack(stack, hovered)?.targets ?? []
}

/** A pile (its last card whole, the others under it) with the cards pointed at brought to the top, else in their own order. */
export function raised<T extends { id: number }>(pile: T[], pointed: ReadonlySet<number>): T[] {
  return pointed.size === 0 ? pile : [...pile.filter((x) => !pointed.has(x.id)), ...pile.filter((x) => pointed.has(x.id))]
}
