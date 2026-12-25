/** What a card found is said to be, wherever it is told. */
export const foundCard = (card: string, coins = 0) => `You found ${card}${coins ? ` and ${coins} coins` : ''}. ${card} is in your album now.`
/** What is said of a chest whose card couldn't be had just then. */
export const STILL = 'What was in the chest is still in it, so open it again in a moment.'
