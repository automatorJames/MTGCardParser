namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Sacrifice, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sacrifice</exampledoc>
[Fallback]
public class SacrificeRule2 : Glyph, ICardSpecific
{
    public override Joiner Joiner => Joiner.None;
    public override Nib[] Nibs => ["add an amount of {b} equal to the ", Nib.This, "d creature's mana value"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.AddMana(
            [
                new Ir.ManaAmount(
                    ["{b}"],
                    new Ir.CharacteristicOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Those,
                            new([CardType.Creature], [Ir.AffectedThisWay.SacrificedThisWay])),
                        "ManaValue"))]));
}
