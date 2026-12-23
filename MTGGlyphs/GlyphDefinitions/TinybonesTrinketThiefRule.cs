namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Tinybones, Trinket Thief, held whole with what it means.</summary>
/// <exampledoc>Tinybones, Trinket Thief</exampledoc>
[Fallback]
public class TinybonesTrinketThiefRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}{b}{b}: each opponent with no cards in hand loses 10 life"];

    // Two players: the one opponent.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}", "{b}", "{b}"])],
        new Ir.Conditional(
            new Ir.HandSize(Player(Ir.PlayerKind.AnyOpponent), 0, Verb: "Has"),
            new Ir.LoseLife(Player(Ir.PlayerKind.EachOpponent), 10)));
}
