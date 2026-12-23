namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Astral Drift, held whole with what it means.</summary>
/// <exampledoc>Astral Drift</exampledoc>
[WholeLine]
public class AstralDriftLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cycle this card or cycle another card while this enchantment is on the battlefield, you may exile target creature. if you do, return that card to the battlefield under its owner's control at the beginning of the next end step"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(You, "CyclesThisCard"),
                Steps(
                    new Ir.Optional(
                        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
                        You),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                        new Ir.Conditional(
                            new Ir.OutcomeCondition(You, "Did"),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                                new("Battlefield"),
                                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))))),
            new Ir.TriggeredAbility(
                new Ir.PlayerEvent(You, "CyclesAnotherCard"),
                Steps(
                    new Ir.Optional(
                        new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")),
                        You),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                        new Ir.Conditional(
                            new Ir.OutcomeCondition(You, "Did"),
                            new Ir.ChangeZone(
                                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                                new("Battlefield"),
                                UnderControlOf: new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))))))]);
}
