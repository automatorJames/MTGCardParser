namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Explosion of Riches, held whole with what it means.</summary>
/// <exampledoc>Explosion of Riches</exampledoc>
[WholeLine]
public class ExplosionOfRichesLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw a card, then each other player may draw a card. whenever a card is drawn this way, ", Nib.This, " deals 5 damage to target opponent chosen at random from among your opponents"];

    // The one opponent is the target chosen at random.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(You, 1),
            new Ir.WhenDone(You, new Ir.DealDamage(ThisCard, [new(5, Player(Ir.PlayerKind.TargetOpponent))])),
            new Ir.Optional(new Ir.Draw(Player(Ir.PlayerKind.EachOpponent), 1), Player(Ir.PlayerKind.EachOpponent)),
            new Ir.Conditional(
                new Ir.OutcomeCondition(Player(Ir.PlayerKind.EachOpponent), "Did"),
                new Ir.WhenDone(You, new Ir.DealDamage(ThisCard, [new(5, Player(Ir.PlayerKind.TargetOpponent))])))));
}
