namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Lunar Whale, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Lunar Whale</exampledoc>
[Fallback]
public class TheLunarWhaleRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as", Nib.This, "attacked this turn, you may play the top card of your library"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            You,
            [new("Play", new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card])))],
            new("Library", You, "Top")),
        new Ir.Happened(new Ir.ObjectEvent(ThisCard, ["Attacked"]), "ThisTurn"));
}
