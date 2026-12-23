namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Emrakul, the Promised End, held whole with what it means.</summary>
/// <exampledoc>Emrakul, the Promised End</exampledoc>
[WholeLine]
public class EmrakulThePromisedEndLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you cast this spell, you gain control of target opponent during that player's next turn. after that turn, that player takes an extra turn"];

    // Control of target opponent during their next turn; an extra turn for them after it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Cast"]),
        Steps(
            new Ir.ControlPlayer(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"), "Turn"),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.ExtraTurn(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")))));
}
