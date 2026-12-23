namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Desolation, held whole with what it means.</summary>
/// <exampledoc>Desolation</exampledoc>
[WholeLine]
public class DesolationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, each player who tapped a land for mana this turn sacrifices a land of their choice. this enchantment deals 2 damage to each player who sacrificed a plains this way"];

    // Each player who tapped a land for mana this turn (History TappedForMana) sacrifices a land; 2 damage to each whose sacrificed land was a plains as it was sacrificed.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        Steps(
            new Ir.Sacrifice(
                new Ir.PlayerSelector(
                    Ir.PlayerKind.EachPlayer,
                    Where: new Ir.Happened(
                        new Ir.PlayerAction(
                            new Ir.Reference(null, "who"),
                            "TappedForMana",
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]))),
                        "ThisTurn")),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Land]), Binding: "#2")),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        2,
                        new Ir.PlayerSelector(
                            Ir.PlayerKind.EachPlayer,
                            Where: new Ir.Happened(
                                new Ir.PlayerAction(
                                    new Ir.Reference(null, "who"),
                                    "Sacrificed",
                                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Plains]))),
                                "ThisWay")))])));
}
