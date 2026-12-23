namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The War Games, held whole with what it means.</summary>
/// <exampledoc>The War Games</exampledoc>
[Fallback]
public class TheWarGamesRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the tokens are goaded for as long as this saga remains on the battlefield"];

    public Ir.IrNode Means => new Ir.KeywordAction(
        [new("Goad", Parameter: "WhileThisRemains")],
        Objects: new Ir.ObjectSelector(Ir.Quantifier.Those, new([TokenWord.Token])));
}
