import { QUIET } from './quiet.ts'
import { type Grade, showdown } from './showdown.ts'
import { type Track, type TrackName, TRACKS } from './score.ts'

// Everything there is to play, by name: the lands' and the towns', the quiet ones, and the showdowns, of which there is one to each land and strength.

export type PieceName = TrackName | keyof typeof QUIET | `showdown/${TrackName}/${Grade}`

export function pieceOf(name: PieceName): Track {
  if (name in TRACKS) return TRACKS[name as TrackName]
  if (name in QUIET) return QUIET[name as keyof typeof QUIET]
  const [, land, grade] = name.split('/')
  return showdown(land as TrackName, Number(grade) as Grade)
}
