import type { ReactNode } from 'react'
import { createPortal } from 'react-dom'

/**
 * Puts something at the edge of the screen while the player walks: in the column down the left or the right, under the name of
 * the place at the top, or below the player with the prompt. It stands in its row there, whatever else is up, and has the look
 * of all the others (index.css, .edge). What is only news, and goes again, is of the class news as well.
 */
export const Edge = ({ side, children }: { side: 'left' | 'right' | 'top' | 'foot'; children: ReactNode }) => createPortal(children, document.querySelector(`.edge > .${side}`)!)
