import { part } from '../../towns/kit.ts'
import { hex, lit } from '../../pixels.ts'
import { candle, CREAM, disc, FRAMES, GOLD, INK } from '../kit.ts'
import { mid, type Odd, PEWTER, stool, TAU, WHITE } from './kit.ts'

// Things with moving parts that only one of the lands has, and puts into its rooms itself.

export const OWN: Record<string, Odd> = {
  // Black: a round table under a fringed cloth where former owners are asked about their cards, with a ball of glass and a card that floats over it. Three tiles by two.
  seance: {
    still(m) {
      const c = hex('#4a2f6a'), hem = hex('#8a5fc0')
      m.tube([0, 0, 0], [0, 0.03, 0], 1.45, 1.45, 26, hex('#2e2438')); for (const [k, q] of [[1.36, hem], [1.3, hex('#2e2438')], [0.95, hem], [0.91, hex('#2e2438')]] as const) disc(m, 0, 0.034 + (1.5 - k) * 0.008, 0, k, q, undefined, 28, k)
      for (let i = 0; i < 5; i++) { const a = (i / 5) * TAU - Math.PI / 2, b = ((i + 2) / 5) * TAU - Math.PI / 2; m.tube([Math.cos(a) * 1.28, 0.038, Math.sin(a) * 1.28], [Math.cos(b) * 1.28, 0.038, Math.sin(b) * 1.28], 0.012, 0.012, 4, hem) }
      m.tube([0, 0.03, 0], [0, 0.56, 0], 0.72, 0.62, 18, c); m.tube([0, 0.56, 0], [0, 0.6, 0], 0.66, 0.66, 20, lit(c, 1.25)); for (let i = 0; i < 22; i++) { const a = (i / 22) * TAU; m.box(Math.cos(a) * 0.67 - 0.02, 0.44, Math.sin(a) * 0.67 - 0.02, 0.04, 0.14, 0.04, i % 2 ? GOLD : hem) }
      m.tube([0, 0.6, 0], [0, 0.68, 0], 0.15, 0.1, 10, GOLD); for (let i = 0; i < 3; i++) { const a = (i / 3) * TAU + 0.5; candle(m, Math.cos(a) * 0.46, 0.6, Math.sin(a) * 0.46, 0.1 + i * 0.05, CREAM, hex('#a8f0ff')) }
      // Letters about the edge that nobody will own to having pushed the glass to; and a cup of tea.
      for (let i = 0; i < 12; i++) { const a = (i / 12) * TAU; m.box(Math.cos(a) * 0.3 - 0.025, 0.601, Math.sin(a) * 0.3 - 0.025, 0.05, 0.006, 0.05, CREAM) } m.tube([-0.2, 0.6, 0.4], [-0.2, 0.67, 0.4], 0.04, 0.055, 8, WHITE)
      for (const [x, z] of [[-1.12, -0.1], [1.12, -0.1], [0, -0.92]]) stool(m, x, z, hem, 0.18); m.soft(1.12, 0.36, -0.1, 0.19, 0.06, 0.18, c, mid); m.tube([-1.12, 0.33, -0.1], [-1.12, 0.36, -0.1], 0.1, 0.1, 9, PEWTER)
    },
    parts: () => [
      part([0, 0.86, 0], m => m.soft(0, 0, 0, 0.1, 0.1, 0.1, hex('#9fe8ff'), mid), (o, t) => { o.scale.set(1 + Math.sin(t * 1.7) * 0.4, 1 + Math.sin(t * 2.3) * 0.4, 1); o.position.x += Math.sin(t * 0.8) * 0.05 }),
      part([0, 1.4, 0], m => { m.box(-0.13, -0.18, -0.008, 0.26, 0.36, 0.016, INK); for (const s of [-1, 1]) { m.box(-0.11, -0.16, s * 0.012 - 0.003, 0.22, 0.32, 0.006, s > 0 ? FRAMES[2] : hex('#7a5638')); m.box(-0.08, 0, s * 0.016 - 0.003, 0.16, 0.12, 0.006, s > 0 ? hex('#9fe8ff') : GOLD) } }, (o, t) => { o.position.y += Math.sin(t * 1.1) * 0.08; o.rotation.y = t * 0.7; o.rotation.z = Math.sin(t * 0.9) * 0.15 }),
      part([0, 0.86, 0], m => m.soft(0, 0, 0, 0.2, 0.2, 0.2, WHITE, mid), () => {}, 0.32),
    ],
  },
}
