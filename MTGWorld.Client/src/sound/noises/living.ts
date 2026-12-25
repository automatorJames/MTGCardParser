import type { Noises } from './index.ts'

/** A town that has become a friend, and the land coming into other hands. */
export const living: Noises = {
  linked: s => { [523, 659, 784, 1047].forEach((f, i) => s.bell(f, 0.9, 0.1, i * 0.11)) },
  changed: s => { for (const at of [0, 0.28, 0.56]) s.tone({ from: 92, to: 52, long: 0.34, vol: 0.2, at }) },
}
