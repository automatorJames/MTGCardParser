namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Chaos Moon, held whole with what it means.</summary>
/// <exampledoc>Chaos Moon</exampledoc>
[WholeLine]
public class ChaosMoonLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each upkeep, count the number of permanents. if the number is odd, until end of turn, red creatures get +1/+1 and whenever a player taps a mountain for mana, that player adds an additional {r}. if the number is even, until end of turn, red creatures get -1/-1 and if a player taps a mountain for mana, that mountain produces colorless mana instead of any other type"];

    // Each upkeep: odd permanents, red creatures +1/+1 and mountains add an extra {r}; even, -1/-1 and mountains make colorless.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.Conditional(
            new Ir.CompareCount(
                new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Permanent]))),
                Ir.Comparison.Odd,
                0),
            Steps(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [ManaColor.Red])),
                    1,
                    1,
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new Ir.Lasting(
                    new Ir.Delayed(
                        new Ir.ObjectEvent(
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Mountain]), Binding: "#2"),
                            ["IsTappedForMana"],
                            Actor: Player(Ir.PlayerKind.AnyPlayer)),
                        new Ir.AddMana([new Ir.ManaAmount(["{r}"])], "Additional")),
                    new Ir.UntilPhase(new("EndOfTurn")))),
            Steps(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [ManaColor.Red])),
                    -1,
                    -1,
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new Ir.Lasting(
                    new Ir.ManaProductionChange(
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Mountain]), Binding: "#2"),
                        Instead: "Colorless"),
                    new Ir.UntilPhase(new("EndOfTurn"))))));
}
