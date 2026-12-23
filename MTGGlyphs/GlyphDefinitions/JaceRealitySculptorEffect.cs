namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Jace, Reality Sculptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Jace, Reality Sculptor</exampledoc>
[Dependent]
public class JaceRealitySculptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile all but the bottom card of each opponent's library"];

    // Exiles all but each opponent's bottom card, with 25+ loyalty among your jaces.
    public Ir.IrNode Means => new Ir.Exile(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new([Ir.ObjectKind.Card], [Not(Ir.Position.Bottom)], Zone: new("Library", Player(Ir.PlayerKind.EachOpponent)))));
}
