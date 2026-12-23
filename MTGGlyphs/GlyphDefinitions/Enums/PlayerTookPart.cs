namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What was done to a player: "(opponent) you attacked this turn", "(opponents) that were dealt combat damage this turn".</summary>
public enum PlayerTookPart
{
    [RegexPattern(@"you attacked this turn")]
    AttackedByYou,

    [RegexPattern(@"(?:that|who) (?:was|were) dealt combat damage this turn")]
    DealtCombatDamage
}
