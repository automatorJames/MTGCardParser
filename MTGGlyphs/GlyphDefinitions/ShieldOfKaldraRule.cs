namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shield of Kaldra, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shield of Kaldra</exampledoc>
[Fallback]
public class ShieldOfKaldraRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equipment named sword of kaldra,", Nib.This, ", and helm of kaldra have indestructible"];

    // Written as a name-based union approximation.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CreatureType.Equipment], With: [new Ir.Named("Sword of Kaldra")])),
                    Keywords: [new("Indestructible")])),
            new Ir.StaticAbility(new Ir.Pump(ThisCard, Keywords: [new("Indestructible")])),
            new Ir.StaticAbility(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([CreatureType.Equipment], With: [new Ir.Named("Helm of Kaldra")])),
                    Keywords: [new("Indestructible")]))]);
}
