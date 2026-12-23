namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Tidal Flats, held whole with what it means.</summary>
/// <exampledoc>Tidal Flats</exampledoc>
[WholeLine]
public class TidalFlatsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{u}{u}: for each attacking creature without flying, its controller may pay {1}. if that player doesn't, creatures you control blocking that creature gain first strike until end of turn"];

    // For each attacking creature without flying, unless its controller pays {1}, your creatures blocking it gain first strike until end of turn.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{u}", "{u}"])],
        new Ir.ForEachOf(
            new Ir.UnlessPaid(
                new Ir.Pump(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [CardType.Creature],
                            Controller: YouControl,
                            With: [new Ir.InCombatWith(new Ir.Reference("#1", "that creature", "creature"), "Blocking")])),
                    Keywords: [new("First strike")],
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new(
                    new Ir.PayMana(["{1}"]),
                    new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that creature", "creature")))),
            new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [CombatState.Attacking], With: [new Ir.HasKeywords(["Flying"], true)]),
                    Binding: "#1"))));
}
