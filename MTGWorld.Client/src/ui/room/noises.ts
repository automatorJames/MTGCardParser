import { settings } from '../../settings.ts'
import { Sound } from '../../sound/sound.ts'

/** The noises of a draft without a world about it: the game's own, with its music shut off. hush is told of a match, over which there is none at all. */
export function roomNoises(hush: (on: boolean) => void) {
  const sound = new Sound(), apply = () => sound.apply({ music: 0, sounds: settings.get().sounds }), unheard = settings.subscribe(apply)
  apply()
  sound.table(true)
  return { noise: (name: string, force = 1) => sound.noise(name, force), table: hush, dispose: () => { unheard(); sound.dispose() } }
}
