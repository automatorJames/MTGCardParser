namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Phyrexian Furnace, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phyrexian Furnace</exampledoc>
[Dependent]
public class PhyrexianFurnaceEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the bottom card of target player's graveyard"];

    public Ir.IrNode Means => new Ir.Exile(
        new Ir.ObjectSelector(
            Ir.Quantifier.Count,
            new([Ir.ObjectKind.Card], [Ir.Position.Bottom], Zone: new("Graveyard", Player(Ir.PlayerKind.TargetPlayer))),
            1));
}
