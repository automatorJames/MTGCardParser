namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Impact Resonance, held whole with what it means.</summary>
/// <exampledoc>Impact Resonance</exampledoc>
[Fallback]
public class ImpactResonanceRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, " deals x damage divided as you choose among any number of target creatures, where x is the greatest amount of damage dealt by a source to a permanent or player this turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    new Ir.Special("GreatestDamageThisTurn"),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Special("AnyNumber")))],
            "AsYouChoose"));
}
