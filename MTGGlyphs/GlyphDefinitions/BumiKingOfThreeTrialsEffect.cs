namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Bumi, King of Three Trials, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Bumi, King of Three Trials</exampledoc>
[Dependent]
public class BumiKingOfThreeTrialsEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["choose up to x, where x is the number of lesson cards in your graveyard —"];

    // ETB modal trigger capped at X = number of Lesson cards in your graveyard.
    public Ir.IrNode Means => new Ir.LetVariable(
        new Ir.ChooseModes("UpToX"),
        "X",
        new Ir.CountOf(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], [new("Lesson", Vocabulary: "SpellSubtype")], Zone: new("Graveyard", You)))));
}
