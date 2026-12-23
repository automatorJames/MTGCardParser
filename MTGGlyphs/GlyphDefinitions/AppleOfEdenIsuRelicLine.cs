namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Apple of Eden, Isu Relic, held whole with what it means.</summary>
/// <exampledoc>Apple of Eden, Isu Relic</exampledoc>
[WholeLine]
public class AppleOfEdenIsuRelicLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, pay 4 life, sacrifice apple of eden: look at target opponent's hand and exile those cards face down. you may play those cards this turn, and mana of any type can be spent to cast them. until end of turn, whenever you play a land or cast a spell this way, its owner draws a card. at the beginning of the next end step, return the exiled cards to their owner's hand. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf(), new Ir.PayLife(4), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                Steps(
                    new Ir.LookAt(
                        You,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))))),
                    new Ir.Exile(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Card],
                                Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                            Binding: "#2"),
                        Manner: "FaceDown"),
                    new Ir.PlayCard(You, new Ir.Reference("#2", "those cards"), Duration: new Ir.ThisTurn()),
                    new Ir.SpendManaAsThough(You, AsThough: "Type", For: [new("Cast", new Ir.Reference("#2", "them"))]),
                    new Ir.Lasting(
                        new Ir.Delayed(
                            new Ir.EffectEvent(
                                new Ir.PlayCard(
                                    You,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Any,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "those cards"))]),
                                        Binding: "#4"))),
                            new Ir.Draw(new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#4", "its")), 1)),
                        new Ir.UntilPhase(new("EndOfTurn"))),
                    new Ir.Delayed(
                        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.AnyPlayer), true)),
                        new Ir.ChangeZone(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Each,
                                new(
                                    [Ir.ObjectKind.Card],
                                    With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#2", "those"))],
                                    Zone: new("Exile"))),
                            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#2", "their"))))))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
