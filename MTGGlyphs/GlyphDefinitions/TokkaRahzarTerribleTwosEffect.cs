namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Tokka & Rahzar, Terrible Twos, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tokka &amp; Rahzar, Terrible Twos</exampledoc>
/// <examplecapture>if the amount of mana spent to cast it was less than its mana value, tokka &amp; rahzar deal 3 damage to that player</examplecapture>
[Dependent]
public class TokkaRahzarTerribleTwosEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if the amount of mana spent to cast it was less than its mana value, tokka & rahzar deal 3 damage to that player"];

    // Mana spent on the spell cast below its mana value; the damage is to its controller, who cast it.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.CompareCount(
            new Ir.AmountOfManaSpent(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell]))),
            Ir.Comparison.Less,
            new Ir.CharacteristicOf(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell])), "ManaValue")),
        new Ir.DealDamage(
            ThisCard,
            [
                new(
                    3,
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.ControllerOf,
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell]))))]));
}
