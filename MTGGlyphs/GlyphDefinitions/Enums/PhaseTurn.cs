namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whose turn a step or phase is on, after it: "during combat on your turn", "during the declare blockers step on an opponent's turn".</summary>
public enum PhaseTurn
{
    [RegexPattern("on your turn")]
    OnYourTurn,

    [RegexPattern("on an opponent's turn")]
    OnAnOpponentsTurn
}
