/**
 * Scry and surveil ask which cards go away; each card says where it goes as it stands (clicking turns it over).
 */
export function sortingOf(text: string): { kept: string; away: string; hint: string } | null {
  if (text.startsWith('Surveil')) return { kept: 'Stays on top', away: 'Into your graveyard', hint: 'Click a card to put it into your graveyard; the rest stay on top.' }
  if (text.startsWith('Scry')) return { kept: 'Stays on top', away: 'To the bottom', hint: 'Click a card to put it on the bottom; the rest stay on top.' }
  return null
}
