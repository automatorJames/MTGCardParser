namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Kaervek's Hex, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kaervek's Hex</exampledoc>
[Fallback]
public class KaerveksHexRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "deals 1 damage to each nonblack creature and an additional 1 damage to each green creature"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(1, new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [Not(ManaColor.Black)]))),
                new(1, new Ir.ObjectSelector(Ir.Quantifier.Each, new([CardType.Creature], [ManaColor.Green])))]));
}
