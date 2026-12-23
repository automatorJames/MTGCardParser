namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Snort, held whole with what it means.</summary>
/// <exampledoc>Snort</exampledoc>
[WholeLine]
public class SnortLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may discard their hand and draw five cards. then ", Nib.This, " deals 5 damage to each opponent who discarded their hand this way"];

    // Two players; a sorcery, so you choose first.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.PlayerDoes(You, new Ir.Optional(Steps(new Ir.Discard(You, new Ir.Special("All")), new Ir.Draw(You, 5)), You)),
            new Ir.PlayerDoes(
                Player(Ir.PlayerKind.EachOpponent),
                new Ir.Optional(Steps(new Ir.Discard(You, new Ir.Special("All")), new Ir.Draw(You, 5)), You)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.AnyOpponent), "Did"),
                new Ir.DealDamage(ThisCard, [new(5, Player(Ir.PlayerKind.EachOpponent))]))));
}
