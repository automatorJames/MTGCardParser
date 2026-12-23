namespace MTGGlyphs.GlyphDefinitions;

/// <summary>The turn scope of a spell picked out by its order, after "you cast": "each turn" ("the second spell you cast each turn") or "this turn" ("the next spell you cast this turn"), or "during each of your turns".</summary>
public enum SpellTurnScope
{
    EachTurn,
    ThisTurn,

    [RegexPattern("during each of your turns")]
    EachOfYourTurns
}
