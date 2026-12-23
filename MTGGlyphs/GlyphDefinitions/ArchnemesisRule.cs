namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Archnemesis, held whole with what it means.</summary>
/// <exampledoc>Archnemesis</exampledoc>
[Fallback]
public class ArchnemesisRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever a player attacks you, you may attach this aura to that player"];

    // The one opponent.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(Player(Ir.PlayerKind.AnyOpponent), "AttacksYou"),
        new Ir.Optional(new Ir.Attach(ThisCard, new Ir.Reference(null, "that player")), You));
}
