namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Keen-Eared Sentry, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Keen-Eared Sentry</exampledoc>
[Fallback]
public class KeenEaredSentryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent can't venture into the dungeon more than once each turn"];

    // Each opponent can't venture into the dungeon more than once each turn.
    public Ir.IrNode Means => new Ir.StaticAbility(new Ir.PlayerCant(Player(Ir.PlayerKind.EachOpponent), "VentureMoreThanOne"));
}
