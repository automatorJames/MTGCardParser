// The pictures of the player beyond the four steps of a walk: 0 and 2 stand, 1 has the right leg forward and 3 the left.
// Where every limb is in each of them is worked out in people/stance.ts.
// Of two, the first leads with the near leg.

/** Heels kicked up behind, legs flung apart, heels clicked together to one side, and knees bent on landing. */
export const TUCK = 4, SPLIT = 5, CLICK = 6, CROUCH = 7
/** One knee up; a leap from foot to foot; a leg trailed behind. */
export const KNEE = [8, 9] as const, BOUND = [10, 11] as const, DRAG = 12
/** Thrown back by something that wouldn't be jumped, and sat down hard. */
export const REEL = 13, SAT = 14
/** A long step with an arm held out for balance; and sunk down on a bent leg. */
export const GLIDE = [15, 16] as const, SLUMP = 17
/** On tiptoe with paws up, looking behind; a high kick and a salute; everything flung out; and on one leg with the arms wide, for turning. */
export const TIPTOE = [18, 19] as const, KICK = 20, STAR = 21, TWIRL = 22
/** How many pictures there are of one view. */
export const POSES = 23
