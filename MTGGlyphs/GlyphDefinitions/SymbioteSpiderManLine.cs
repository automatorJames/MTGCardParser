namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Symbiote Spider-Man, held whole with what it means.</summary>
/// <exampledoc>Symbiote Spider-Man</exampledoc>
[WholeLine]
public class SymbioteSpiderManLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["find new host — {2}{u/b}, exile this card from your graveyard: put a +1/+1 counter on target creature you control. it gains this card's other abilities. activate only as a sorcery"];

    // A +1/+1 counter, and the card's combat damage trigger for good.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.FlavorAbility(
                "find new host",
                new Ir.ActivatedAbility(
                    [
                        new Ir.PayMana(["{2}", "{u/b}"]),
                        new Ir.ActionCost(
                            new Ir.Exile(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(With: [new Ir.Related(Ir.Relation.Is, ThisCard)], Zone: new("Graveyard", You)),
                                    1)))],
                    Steps(
                        new Ir.PutCounters(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Target,
                                new([CardType.Creature], Controller: YouControl),
                                Binding: "#2"),
                            new("+1/+1", 1)),
                        new Ir.GrantAbility(
                            new Ir.Reference("#2", "it"),
                            new Ir.TriggeredAbility(
                                new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                                Steps(
                                    new Ir.LookAt(
                                        You,
                                        new Ir.ObjectSelector(
                                            Ir.Quantifier.Count,
                                            new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                            new Ir.Special("ThatMany"))),
                                    Steps(
                                        new Ir.ChangeZone(
                                            new Ir.ObjectSelector(
                                                Ir.Quantifier.Count,
                                                new(With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference(null, "them"))]),
                                                1),
                                            new("Hand", You)),
                                        new Ir.ChangeZone(
                                            new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                                            new("Graveyard", You))))))))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
