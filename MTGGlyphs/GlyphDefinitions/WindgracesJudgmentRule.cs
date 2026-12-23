namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Windgrace's Judgment, held whole with what it means.</summary>
/// <exampledoc>Windgrace's Judgment</exampledoc>
[Fallback]
public class WindgracesJudgmentRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for any number of opponents, destroy target nonland permanent that player controls"];

    // Two players: one opponent.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Destroy(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Permanent], [Not(CardType.Land)], new(Player(Ir.PlayerKind.AnyOpponent))),
                UpTo: true,
                Binding: "#1")));
}
