namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyresis Outbreak, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Phyresis Outbreak</exampledoc>
/// <examplecapture>then each creature your opponents control gets -1/-1 until end of turn for each poison counter its controller has</examplecapture>
[Fallback]
public class PhyresisOutbreakRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then each creature your opponents control gets -1/-1 until end of turn for each poison counter its controller has"];

    // One opponent in a two-player game.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.YourOpponents))),
                Binding: "#1"),
            -1,
            -1,
            Duration: new Ir.UntilPhase(new("EndOfTurn")),
            PerEach: new Ir.CountOf(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Counter],
                        [new("poison", Vocabulary: "CounterKind")],
                        new(Player(Ir.PlayerKind.AnyOpponent), "Has"))))));
}
