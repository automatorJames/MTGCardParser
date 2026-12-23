namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of The Celestial Toymaker, held whole with what it means.</summary>
/// <exampledoc>The Celestial Toymaker</exampledoc>
[Fallback]
public class TheCelestialToymakerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of each end step, each opponent loses 2 life for each spell or ability that caused one or more players to guess or to group cards or permanents into a pile this turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.EachPlayer))),
        new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), new Ir.Product(2, new Ir.Special("GuessesAndPilesThisTurn"))));
}
