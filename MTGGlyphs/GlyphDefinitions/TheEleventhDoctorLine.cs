namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Eleventh Doctor, held whole with what it means.</summary>
/// <exampledoc>The Eleventh Doctor</exampledoc>
[WholeLine]
public class TheEleventhDoctorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i. am. talking! — whenever ", Nib.This, " deals combat damage to a player, you may exile a card from your hand with a number of time counters on it equal to its mana value. if it doesn't have suspend, it gains suspend"];

    // As The Tenth Doctor.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "i. am. talking!",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
            Steps(
                new Ir.Optional(
                    new Ir.Exile(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), Binding: "#1")),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    Steps(
                        new Ir.PutCounters(
                            new Ir.Reference("#1", "it"),
                            new("time", new Ir.CharacteristicOf(new Ir.Reference("#1", "it"), "ManaValue"))),
                        new Ir.Conditional(
                            new Ir.HasKeywordsCondition(new Ir.Reference("#1", "it"), ["Suspend"], true),
                            new Ir.Pump(new Ir.Reference("#1", "it"), Keywords: [new("Suspend")])))))));
}
