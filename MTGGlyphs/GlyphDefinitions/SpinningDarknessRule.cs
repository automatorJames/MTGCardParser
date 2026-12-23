namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Spinning Darkness, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Spinning Darkness</exampledoc>
[Fallback]
public class SpinningDarknessRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may exile the top three black cards of your graveyard rather than pay this spell's mana cost"];

    public Ir.IrNode Means => new Ir.AlternativeCost(
        new Ir.ActionCost(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top, ManaColor.Black], Zone: new("Graveyard", You)),
                    3))),
        "ThisSpellsManaCost");
}
