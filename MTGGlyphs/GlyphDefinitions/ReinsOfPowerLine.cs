namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Reins of Power, held whole with what it means.</summary>
/// <exampledoc>Reins of Power</exampledoc>
[WholeLine]
public class ReinsOfPowerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["untap all creatures you control and all creatures target opponent controls. you and that opponent each gain control of all creatures the other controls until end of turn. those creatures gain haste until end of turn"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Untap(
                new Ir.Union(
                    [
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([CardType.Creature], Controller: new(Player(Ir.PlayerKind.TargetOpponent))),
                            Binding: "#2")])),
            // All of each, however many the other has; both named before either changes hands.
            new Ir.GainControl(You, new Ir.Reference("#2", "all creatures that opponent controls"), new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.GainControl(Player(Ir.PlayerKind.TargetOpponent), new Ir.Reference("#1", "all creatures you control"), new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Pump(
                new Ir.Union([new Ir.Reference("#1", "those creatures"), new Ir.Reference("#2", "those creatures")]),
                Keywords: [new("Haste")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
