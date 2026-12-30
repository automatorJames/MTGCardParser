import { LEAST, MOST } from './size.ts'

/** The slider at the top of a counter for how large the cards are. */
export const CardSize = ({ width, onSize }: { width: number; onSize(n: number): void }) => (
  <label className="card-size">Card size <input type="range" min={LEAST} max={MOST} step={5} value={width} onChange={e => onSize(Number(e.target.value))} /></label>
)
