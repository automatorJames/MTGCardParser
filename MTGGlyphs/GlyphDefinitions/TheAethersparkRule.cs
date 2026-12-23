namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of The Aetherspark, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>The Aetherspark</exampledoc>
/// <examplecapture>as long as {this} is attached to a creature, {this} can't be attacked and has "whenever equipped creature deals combat damage during your turn, put that many loyalty counters on {this}</examplecapture>
[Fallback]
public class TheAethersparkRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as", Nib.This, "is attached to a creature,", Nib.This, "can't be attacked and has \"whenever equipped creature deals combat damage during your turn, put that many loyalty counters on", Nib.This];

    // Attached: can't be attacked, and loyalty from the equipped creature's combat damage on your turn.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.CombatRestriction(ThisCard, ["BeAttacked"]),
                new Ir.Did(new Ir.Remains(ThisCard, "Attached"))),
            new Ir.StaticAbility(
                new Ir.GrantAbility(
                    ThisCard,
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Attached,
                                new([CardType.Creature], [AttachedBy.Equipped]),
                                Binding: "#1"),
                            ["DealsCombatDamage"]),
                        new Ir.PutCounters(ThisCard, new("loyalty", new Ir.Special("ThatMany"))),
                        new Ir.ItsPhase(new("Turn", Whose: You)))),
                new Ir.Did(new Ir.Remains(ThisCard, "Attached")))]);
}
