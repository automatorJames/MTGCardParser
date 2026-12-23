namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Steamcore Scholar, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Steamcore Scholar</exampledoc>
[Fallback]
public class SteamcoreScholarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then discard two cards unless you discard an instant or sorcery card or a creature card with flying"];

    // Draw two, then discard two unless you discard an instant, sorcery, or flying creature card.
    public Ir.IrNode Means => new Ir.UnlessPaid(
        new Ir.Discard(You, 2),
        new(
            new Ir.ActionCost(
                new Ir.Discard(
                    You,
                    1,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.Satisfying(
                                new Ir.Or(
                                    [
                                        new Ir.ObjectIs(new Ir.Reference(null, "who"), [CardType.Instant, CardType.Sorcery]),
                                        new Ir.And(
                                            [
                                                new Ir.ObjectIs(new Ir.Reference(null, "who"), [CardType.Creature]),
                                                new Ir.HasKeywordsCondition(new Ir.Reference(null, "who"), ["Flying"])])]))])))));
}
