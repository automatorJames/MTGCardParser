namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The clause ending a token description that says the tokens enter in combat: "that's attacking"/"that are attacking", "that's tapped and attacking"/"that are tapped and attacking" - "two 1/1 white soldier creature tokens that are tapped and attacking".</summary>
public enum EntersAttacking
{
    // "… that's tapped and attacking that player": with two players, the player attacked is the defending player, whom a
    // token put onto the battlefield attacking attacks.
    [RegexPattern("that's tapped and attacking", "that are tapped and attacking", "that's tapped and attacking that player", "that are tapped and attacking that player", "that's tapped and attacking that opponent", "that are tapped and attacking that opponent", "that(?:'s| are) tapped and attacking that player or a planeswalker they control")]
    TappedAndAttacking,

    [RegexPattern("that's attacking", "that are attacking", "that's attacking that player", "that are attacking that player", "that's attacking that opponent", "that are attacking that opponent")]
    Attacking
}
