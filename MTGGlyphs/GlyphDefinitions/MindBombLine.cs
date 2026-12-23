namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mind Bomb, held whole with what it means.</summary>
/// <exampledoc>Mind Bomb</exampledoc>
[WholeLine]
public class MindBombLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may discard up to three cards. ", Nib.This, " deals damage to each player equal to 3 minus the number of cards they discarded this way"];

    // 'May discard up to three' is a discard of zero to three, each player choosing; then each player is dealt 3 minus the cards they discarded this way.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Discard(Player(Ir.PlayerKind.EachPlayer), 3, UpTo: true),
            new Ir.DealDamage(
                ThisCard,
                [
                    new(
                        new Ir.Arithmetic(
                            3,
                            "Minus",
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Those,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        [Ir.AffectedThisWay.DiscardedThisWay],
                                        new(new Ir.Reference(null, "they")))))),
                        Player(Ir.PlayerKind.EachPlayer))])));
}
