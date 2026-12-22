namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Mindmoil, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mindmoil</exampledoc>
[Dependent]
public class MindmoilEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put the cards in your hand on the bottom of your library in any order, then draw that many cards"];

    public Ir.IrNode Means => Steps(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You))),
            new("Library", You, "Bottom", "AnyOrder")),
        new Ir.Draw(You, new Ir.Special("ThatMany")));
}
