namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Great Synthesis, held whole with what it means.</summary>
/// <exampledoc>The Great Synthesis</exampledoc>
[WholeLine]
public class TheGreatSynthesisLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — draw cards equal to the number of cards in your hand. you have no maximum hand size for as long as you control this saga"];

    // No maximum hand size while the saga is yours.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ChapterAbility(
                [1],
                new Ir.Draw(
                    You,
                    new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Hand", You)))))),
            new Ir.StaticAbility(new Ir.NoMaximumHandSize(You))]);
}
