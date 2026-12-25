import { ASLEEP } from './world.ts'

/** Asks again and again for as long as the game's server doesn't answer, and says whether it is so, until it does or whoever asks has gone. */
export async function insist<T>(ask: () => Promise<T>, silent: (is: boolean) => void, gone: () => boolean, apart = 2000): Promise<T> {
  for (;;) {
    try { const answer = await ask(); silent(false); return answer } catch (e) {
      const asleep = (e as Error).message === ASLEEP
      if (!asleep || gone()) { if (!asleep) silent(false); throw e }
      silent(true)
      await new Promise(f => setTimeout(f, apart))
      if (gone()) throw e
    }
  }
}
