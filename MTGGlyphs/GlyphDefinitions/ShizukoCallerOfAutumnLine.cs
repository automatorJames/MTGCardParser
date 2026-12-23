namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Shizuko, Caller of Autumn, held whole with what it means.</summary>
/// <exampledoc>Shizuko, Caller of Autumn</exampledoc>
[WholeLine]
public class ShizukoCallerOfAutumnLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each player's upkeep, that player adds {g}{g}{g}. until end of turn, they don't lose this mana as steps and phases end"];

    // That player adds {G}{G}{G} and keeps unspent mana until end of turn.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.PlayerSelector(Ir.PlayerKind.EachPlayer, Binding: "#1"))),
        new Ir.PlayerDoes(
            Player(Ir.PlayerKind.ThatPlayer),
            Steps(new Ir.AddMana([new Ir.ManaAmount(["{g}", "{g}", "{g}"])]), new Ir.ManaDoesntEmpty(new Ir.ThisTurn()))));
}
