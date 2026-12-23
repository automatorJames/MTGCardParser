namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mjölnir, Hammer of Thor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mjölnir, Hammer of Thor</exampledoc>
[Fallback]
public class MjolnirHammerOfThorRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["equip worthy {1} (a creature is worthy if it's a legendary non-villain that's red and/or white"];

    // Equip {1}, to a worthy creature: a legendary non-Villain that's red and/or white.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{1}"])],
                new Ir.Attach(
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [CardType.Creature],
                            [Supertype.Legendary, Not(CreatureType.Villain)],
                            YouControl,
                            [new Ir.QualifierChoice([ManaColor.Red, ManaColor.White])])))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
