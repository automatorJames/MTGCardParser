namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Calix, Destiny's Hand, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Calix, Destiny's Hand</exampledoc>
[Dependent]
public class CalixDestinysHandEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile target creature or enchantment you don't control until target enchantment you control leaves the battlefield"];

    public Ir.IrNode Means => new Ir.Exile(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([CardType.Creature, CardType.Enchantment], Controller: new(You, Negated: true)),
            Binding: "#1"),
        new Ir.UntilEvent(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Enchantment], Controller: YouControl), Binding: "#2"),
                ["LeavesTheBattlefield"])));
}
