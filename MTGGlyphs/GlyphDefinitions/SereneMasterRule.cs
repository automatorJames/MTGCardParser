namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Serene Master, held whole with what it means.</summary>
/// <exampledoc>Serene Master</exampledoc>
[Fallback]
public class SereneMasterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this creature blocks, exchange its power and the power of target creature it's blocking until end of combat"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Blocks"]),
        // No exchange once this has gone.
        new Ir.LetVariable(
            new Ir.Conditional(new Ir.IsInZone(ThisCard, new("Battlefield")), Steps(
                new Ir.Pump(
                    new Ir.Reference("#1", "it"),
                    BaseStats: new(new Ir.CharacteristicOf(ThisCard, "Power"), null),
                    Duration: new Ir.UntilPhase(new("EndOfCombatStep"))),
                new Ir.Pump(
                    ThisCard,
                    BaseStats: new(new Ir.Variable("X"), null),
                    Duration: new Ir.UntilPhase(new("EndOfCombatStep"))))),
            "X",
            new Ir.CharacteristicOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard, "BlockedBy")]),
                    Binding: "#1"),
                "Power")));
}
