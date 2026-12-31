/**
 * Someone who stands between the player and the rest of the world: at a pass between two lands, or in a keep. Beating
 * one brings out the next set. What they play, and their cheat, is the server's (Guardians/Guardian.cs), by the same key.
 */
export interface Guardian {
  key: string;
  /** The name of their sprite (art/beasts/guardians-passes.ts and guardians-keeps.ts). */
  look: string;
  name: string;
  title: string;
  /** 0 to 4 for white, blue, black, red and green; empty for someone who plays artifacts alone. */
  colors: number[];
  /** A lodger lives in a keep as well, but holds nothing: beating one brings no set nearer, only their trove. */
  home: 'pass' | 'keep' | 'lodging';
  lines: {
    /** When one walks up to them. */
    greet: string[];
    /** As the duel begins. */
    begin: string[];
    /** When they win it. */
    win: string[];
    /** When they are beaten. */
    lose: string[];
    /** For ever after that. */
    after: string[];
  };
  /** What they say of their cheat before the duel, by stage: early, middle and late. */
  cheat: string[];
}
