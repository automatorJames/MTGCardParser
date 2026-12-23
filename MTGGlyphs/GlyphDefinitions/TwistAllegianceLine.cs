namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Twist Allegiance, held whole with what it means.</summary>
/// <exampledoc>Twist Allegiance</exampledoc>
[WholeLine]
public class TwistAllegianceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you and target opponent each gain control of all creatures the other controls until end of turn. untap those creatures. those creatures gain haste until end of turn"];

    // Each player takes the other's creatures until end of turn (not an exchange: one side may be empty); all of them untap and gain haste. The untap and haste sentences are folded in so that 'those creatures' is both sides.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    Binding: "#2"),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.GainControl(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], [Not(FromAmongCards.AmongThem)], YouControl),
                    Binding: "#3"),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Untap(new Ir.Union([new Ir.Reference("#2", "those creatures"), new Ir.Reference("#3", "those creatures")])),
            new Ir.Pump(
                new Ir.Union([new Ir.Reference("#2", "those creatures"), new Ir.Reference("#3", "those creatures")]),
                Keywords: [new("Haste")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
