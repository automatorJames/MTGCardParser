namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Call for Aid, held whole with what it means.</summary>
/// <exampledoc>Call for Aid</exampledoc>
[WholeLine]
public class CallForAidLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of all creatures target opponent controls until end of turn. untap those creatures. they gain haste until end of turn. you can't attack that player this turn. you can't sacrifice those creatures this turn"];

    // One opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.GainControl(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([CardType.Creature], Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"))),
                    Binding: "#2"),
                new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Untap(new Ir.Reference("#2", "those creatures")),
            new Ir.Pump(new Ir.Reference("#2", "they"), Keywords: [new("Haste")], Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.CombatRestriction(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                ["Attack"],
                Recipient: "APlayer",
                Duration: new Ir.ThisTurn()),
            new Ir.CombatRestriction(new Ir.Reference("#2", "those creatures"), ["BeSacrificed"], Duration: new Ir.ThisTurn())));
}
