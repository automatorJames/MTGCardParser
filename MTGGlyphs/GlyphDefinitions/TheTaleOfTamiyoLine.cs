namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Tale of Tamiyo, held whole with what it means.</summary>
/// <exampledoc>The Tale of Tamiyo</exampledoc>
[WholeLine]
public class TheTaleOfTamiyoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["iv — exile any number of target instant, sorcery, and/or tamiyo planeswalker cards from your graveyard. copy them. you may cast any number of the copies"];

    // Instant, sorcery, and/or Tamiyo planeswalker cards: any of them (Tamiyo is a planeswalker type only planeswalkers have; the parse lost sorcery).
    public Ir.IrNode Means => new Ir.ChapterAbility(
        [4],
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery, PlaneswalkerType.Tamiyo])],
                        Zone: new("Graveyard", You)),
                    new Ir.Special("AnyNumber"))),
            new Ir.CopySpell(new Ir.Reference(null, "them")),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])))]),
                        new Ir.Special("AnyNumber"))),
                You)));
}
