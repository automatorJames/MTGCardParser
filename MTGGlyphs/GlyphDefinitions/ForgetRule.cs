namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Forget, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Forget</exampledoc>
[Fallback]
public class ForgetRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target player discards two cards, then draws as many cards as they discarded this way"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Discard(new Ir.PlayerSelector(Ir.PlayerKind.TargetPlayer, Binding: "#1"), 2),
            new Ir.Draw(new Ir.Reference("#1", "they"), new Ir.Special("ThatMany"))));
}
