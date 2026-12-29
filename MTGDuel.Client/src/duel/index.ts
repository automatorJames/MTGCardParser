// The duel module: what the larger game imports to put a duel on screen.
export { DuelView, type DuelViewProps } from './DuelView'
export { SignalRTransport, WatchTransport, hubConnection, type DuelTransport, type DuelEvents } from './transport'
export { useDuel } from './store'
export { pictures, prefetchCards, useCard } from './cards'
export { Card } from './components/Card'
export { useNextCards } from './components/NextCards'
export type * from './types'
