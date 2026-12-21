namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Permanents narrowed to those that entered the battlefield under your control this turn, said of what you did: "you had enter the battlefield under your control this turn" ("the number of nontoken creatures you had enter the battlefield under your control this turn"), or "you created this turn" ("the number of tokens you created this turn": a token you create enters under your control).</summary>
/// <exampledoc>Gyome, Master Chef</exampledoc>
/// <examplecapture>you had enter the battlefield under your control this turn</examplecapture>
[Dependent]
public class EnteredUnderYouThisTurn : Glyph
{
    public override Nib[] Nibs => [Alt("you had enter the battlefield under your control this turn", "you created this turn")];
}
