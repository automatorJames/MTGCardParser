namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Suppress, held whole with what it means.</summary>
/// <exampledoc>Suppress</exampledoc>
[WholeLine]
public class SuppressLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player exiles all cards from their hand face down. at the beginning of the end step of that player's next turn, that player returns those cards to their hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], Zone: new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"))),
                    new Ir.Special("All"),
                    Binding: "#2"),
                Manner: "FaceDown"),
            // The end step of their next turn, not of this one when it is theirs: set up as that turn comes.
            new Ir.Delayed(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", new Ir.Reference("#1", "that player"), true)),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                    new Ir.ChangeZone(new Ir.Reference("#2", "those cards", "card"), new("Hand", new Ir.Reference("#1", "that player")))))));
}
