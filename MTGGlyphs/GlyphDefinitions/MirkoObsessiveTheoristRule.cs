namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mirko, Obsessive Theorist, held whole with what it means.</summary>
/// <exampledoc>Mirko, Obsessive Theorist</exampledoc>
[Fallback]
public class MirkoObsessiveTheoristRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your end step, you may return target creature card with power less than mirko's from your graveyard to the battlefield with a finality counter on it"];

    // At the beginning of your end step, you may return target creature card with power less than {this}'s power from your graveyard to the battlefield with a finality counter on it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", You)),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Creature],
                        With: [new Ir.CharacteristicCompared("Power", Ir.Comparison.Less, ThisCard, "Power")],
                        Zone: new("Graveyard", You))),
                new("Battlefield"),
                With: [new Ir.PutCounters(null, new("finality", 1))]),
            You));
}
