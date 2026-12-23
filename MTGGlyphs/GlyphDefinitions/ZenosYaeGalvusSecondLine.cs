namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Zenos yae Galvus, held whole with what it means.</summary>
/// <exampledoc>Zenos yae Galvus // Shinryu, Transcendent Rival</exampledoc>
[WholeLine]
public class ZenosYaeGalvusSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["my first friend — when zenos yae galvus enters, choose a creature an opponent controls. until end of turn, creatures other than zenos yae galvus and the chosen creature get -2/-2"];

    // ZenosYaeGalvusRule2.
    public Ir.IrNode Means => new Ir.FlavorAbility(
        "my first friend",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            Steps(
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.AnyOpponent))),
                            Binding: "#1")]),
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.OtherThan,
                                    new Ir.Union([ThisCard, new Ir.Reference("#1", "the chosen creature", "creature")]))]),
                        Binding: "#2"),
                    -2,
                    -2,
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))))));
}
