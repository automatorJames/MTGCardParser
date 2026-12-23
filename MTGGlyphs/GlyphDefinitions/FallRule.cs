namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Fall, held whole with what it means.</summary>
/// <exampledoc>Fall</exampledoc>
[Fallback]
public class FallRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player reveals two cards at random from their hand, then discards each nonland card revealed this way"];

    // As Nebuchadnezzar: two cards revealed at random, then each nonland one revealed discarded.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Manner.AtRandom], Zone: new("Hand", Player(Ir.PlayerKind.ThatPlayer))),
                    2)),
            new Ir.Discard(
                Player(Ir.PlayerKind.ThatPlayer),
                new Ir.Special("All"),
                new([Ir.ObjectKind.Card], [new("Revealed", Vocabulary: "Provenance"), Not(CardType.Land)]))));
}
