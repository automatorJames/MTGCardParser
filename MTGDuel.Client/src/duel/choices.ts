// How a choice the engine offers reads on its button.

const PIP: Record<string, string> = { White: '{W}', Blue: '{U}', Black: '{B}', Red: '{R}', Green: '{G}', Colorless: '{C}' }

/** One of the choices as shown: a color, where all of them are colors, with its mana symbol before it. */
export const choiceText = (choice: string, all: string[]) => (all.every((x) => x in PIP) ? `${PIP[choice]} ${choice}` : choice)
