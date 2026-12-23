namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Dream Cache, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Dream Cache</exampledoc>
[Fallback]
public class DreamCacheRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["draw three cards, then put two cards from your hand both on top of your library or both on the bottom of your library"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Draw(You, 3),
            new Ir.ChoiceOf(
                [
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), 2),
                        new("Library", You, "Top")),
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(Ir.Quantifier.Count, new([Ir.ObjectKind.Card], Zone: new("Hand", You)), 2),
                        new("Library", You, "Bottom"))])));
}
