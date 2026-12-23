namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vincent's Limit Break, held whole with what it means.</summary>
/// <exampledoc>Vincent's Limit Break</exampledoc>
[WholeLine]
public class VincentsLimitBreakSecondLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• death gigas — {1} — 5/2"];

    // Base 5/2 and back when it dies, until end of turn.
    public Ir.IrNode Means => new Ir.Mode(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Controller: YouControl), Binding: "#1"),
                BaseStats: new(5, 2),
                Duration: new Ir.UntilPhase(new("EndOfTurn"))),
            new Ir.Lasting(
                new Ir.GrantAbility(
                    new Ir.Reference("#1", "it", "creature"),
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(ThisCard, ["Dies"]),
                        new Ir.ChangeZone(
                            ThisCard,
                            new("Battlefield"),
                            true,
                            new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
                new Ir.UntilPhase(new("EndOfTurn")))),
        new Ir.PayMana(["{1}"]));
}
