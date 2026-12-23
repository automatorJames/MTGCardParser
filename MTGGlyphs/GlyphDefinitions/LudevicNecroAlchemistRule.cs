namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Ludevic, Necro-Alchemist, held whole with what it means.</summary>
/// <exampledoc>Ludevic, Necro-Alchemist</exampledoc>
[Fallback]
public class LudevicNecroAlchemistRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's end step, that player may draw a card if a player other than you lost life this turn"];

    // Two players: a player other than you is your opponent (OpponentLostLife).
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        new Ir.Conditional(
            new Ir.Happened(new Ir.NamedEvent("OpponentLostLife"), "ThisTurn"),
            new Ir.Optional(
                new Ir.Draw(new Ir.Reference("#1", "that player", "player"), 1),
                new Ir.Reference("#1", "that player", "player"))),
        new Ir.Happened(new Ir.NamedEvent("OpponentLostLife"), "ThisTurn"));
}
