import { dress } from '../characters.ts'
import { hex } from '../pixels.ts'
import type { LookArt } from './index.ts'

/** Those who keep the stores (world/shops/keepers.ts), and the innkeepers. */
export const KEEPERS: LookArt[] = [
  { look: 'guildmistress', dressed: () => dress('#dca77f', '#e6e2dc', '#f4ecd6', '#d9a83a', '#8a7a5a', 'folk', { robe: true, locks: 'bun', cape: hex('#2f5fa8'), hold: 'staff' }) },
  { look: 'steward', dressed: () => dress('#e8b98f', '#e2b33c', '#cfd5de', '#e2b33c', '#8d94a3', 'helm', { cape: hex('#a83a48'), wide: 1 }) },
  { look: 'tidekeeper', dressed: () => dress('#6fc3b2', '#e0604a', '#f0ead8', '#2f73c0', '#2b3f66', 'fin', { apron: hex('#e8c23a') }) },
  { look: 'gondolier', dressed: () => dress('#c98f63', '#2a211f', '#f6f2ea', '#2f5fa8', '#24304a', 'folk', { locks: 'short', cut: 'stripes', hat: 'brim', hatColor: hex('#e8d49a'), beard: true, hold: 'staff' }) },
  { look: 'auctioneer', dressed: () => dress('#8fd0c0', '#2f5f8e', '#24406a', '#e8c86a', '#1d2c48', 'fin', { cape: hex('#7a2f4a'), hold: 'club' }) },
  { look: 'pawnbroker', dressed: () => dress('#c8c0b4', '#1d1a24', '#3a2f44', '#c8a24a', '#241c2c', 'bald', { cut: 'vest', beard: true, cape: hex('#1f1828'), short: 0 }) },
  { look: 'widow', dressed: () => dress('#d8ccc4', '#4a4256', '#221a2a', '#a07fd0', '#1a141f', 'hood', { robe: true, cape: hex('#2f2440'), hold: 'cane' }) },
  { look: 'smith', dressed: () => dress('#b8744a', '#d2481f', '#8a3a24', '#ffb347', '#3a2a28', 'folk', { locks: 'long', apron: hex('#4a3630'), wide: 2, hold: 'club' }) },
  { look: 'goblinsmith', dressed: () => dress('#8fbe4a', '#8fbe4a', '#5a4a44', '#e0a040', '#3a2c28', 'ears', { short: 4, wide: 1, apron: hex('#8a4a2c'), hold: 'club' }) },
  { look: 'treekeeper', dressed: () => dress('#a9714a', '#7aa04a', '#5f8f3a', '#e8d98a', '#6a5230', 'folk', { robe: true, locks: 'curly', hat: 'feather', hatColor: hex('#3f6a2a'), pack: true }) },
  { look: 'forester', dressed: () => dress('#c98f63', '#b8b0a0', '#6a5a34', '#9aba5a', '#4a3a24', 'folk', { locks: 'none', beard: true, hat: 'hood', hatColor: hex('#4a7a34'), cape: hex('#3a5f2a'), hold: 'staff', wide: 1 }) },
  { look: 'attendant', dressed: () => dress('#b8c0cc', '#e8edf2', '#e8edf2', '#4ad0c0', '#7a828e', 'helm', { wide: 1 }) },
  { look: 'mechanic', dressed: () => dress('#7d4f33', '#2a211f', '#d8803a', '#f0e6d0', '#d8803a', 'folk', { locks: 'bun', hat: 'cap', hatColor: hex('#4ab0a8'), cut: 'vest', wide: 1 }) },
  { look: 'knitter', dressed: () => dress('#e8c4a8', '#e4dfe8', '#b0609c', '#f0c070', '#6a4a6a', 'folk', { robe: true, locks: 'bun', apron: hex('#f0e6d8'), cape: hex('#7a5a90'), wide: 1 }) },
  { look: 'winder', dressed: () => dress('#d8a080', '#c8683a', '#4f8f9c', '#f0e0c0', '#5a4a44', 'folk', { locks: 'short', beard: true, cut: 'stripes', hat: 'cap', hatColor: hex('#c8563f'), wide: 1 }) },
  { look: 'digger', dressed: () => dress('#a9714a', '#2a211f', '#d8c08a', '#3f8f8c', '#8a6a4a', 'folk', { locks: 'bun', hat: 'brim', hatColor: hex('#c8a870'), cut: 'vest', pack: true }) },
  { look: 'waterman', dressed: () => dress('#c98f63', '#e8e4da', '#7ab0b0', '#f0e0b0', '#a88a5a', 'folk', { locks: 'none', beard: true, hat: 'brim', hatColor: hex('#e8d49a'), short: 1 }) },
  { look: 'postmistress', dressed: () => dress('#dca77f', '#7a4a34', '#3f5f54', '#e0b050', '#2f3a38', 'folk', { robe: true, locks: 'bun', hat: 'cap', hatColor: hex('#2f4a44') }) },
  { look: 'sorterman', dressed: () => dress('#7d4f33', '#c8c4bc', '#b8703a', '#f0d890', '#3f3a34', 'folk', { locks: 'short', beard: true, apron: hex('#5a4a3a'), hat: 'cap', hatColor: hex('#8a3f34'), wide: 1 }) },
  // Those who keep the gates at night.
  { look: 'watchman', dressed: () => dress('#c98f63', '#6a5a50', '#3a4664', '#e8c25a', '#2a2f44', 'folk', { locks: 'short', beard: true, hat: 'cap', hatColor: hex('#2a3350'), cape: hex('#26304e'), hold: 'staff', wide: 1 }) },
  { look: 'watchwoman', dressed: () => dress('#7d4f33', '#2a211f', '#3a4664', '#e8c25a', '#2a2f44', 'folk', { locks: 'bun', hat: 'cap', hatColor: hex('#2a3350'), cape: hex('#26304e'), hold: 'staff' }) },
  { look: 'host', dressed: () => dress('#e8b98f', '#a8401f', '#7a4a34', '#f0e0b0', '#4a3a30', 'folk', { locks: 'short', beard: true, apron: hex('#f0e6d0'), wide: 2 }) },
  { look: 'hostess', dressed: () => dress('#a9714a', '#2a211f', '#8a4a4f', '#f0d890', '#4a3a3a', 'folk', { locks: 'bun', apron: hex('#f3ead0'), robe: true, wide: 1 }) },
]
