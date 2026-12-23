namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Guardian Archon, held whole with what it means.</summary>
/// <exampledoc>Guardian Archon</exampledoc>
[Fallback]
public class GuardianArchonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the player you chose: you and target permanent you control each gain protection from the chosen player until end of turn"];

    // The one opponent.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [],
        Steps(
            new Ir.Pump(
                You,
                Keywords: [new("Protection", Parameter: "each of your opponents")],
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Permanent], Controller: YouControl), Binding: "#1"),
                Keywords: [new("Protection", Parameter: "each of your opponents")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
