namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Carpet of Flowers, held whole with what it means.</summary>
/// <exampledoc>Carpet of Flowers</exampledoc>
[WholeLine]
public class CarpetOfFlowersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each of your main phases, if you haven't added mana with this ability this turn, you may add x mana of any one color, where x is the number of islands target opponent controls"];

    // At the beginning of each of your main phases, if you haven't added mana with this ability this turn, you may add X mana of any one color where X is the number of Islands target opponent controls.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EachMainPhase", "Beginning", You)),
        new Ir.Optional(
            new Ir.AddMana(
                [
                    new Ir.ManaChoice(
                        new Ir.CountOf(
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([LandType.Island], Controller: new(Player(Ir.PlayerKind.TargetOpponent))))),
                        "AnyOneColor")]),
            You),
        new Ir.Happened(new Ir.NamedEvent("YouDidntAddManaWithThisThisTurn"), "ThisTurn"));
}
