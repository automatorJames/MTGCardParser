namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of An Unearthly Child, held whole with what it means.</summary>
/// <exampledoc>An Unearthly Child</exampledoc>
[WholeLine]
public class AnUnearthlyChildLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i, ii, iii — reveal cards from the top of your library until you reveal a doctor card, a card with doctor's companion, or a vehicle card. put that card into your hand and the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1, 2, 3],
        Steps(
            new Ir.RevealUntil(
                You,
                "Reveal",
                new("Library", You),
                new Ir.PlayerAction(
                    You,
                    "Reveal",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Satisfying(
                                    new Ir.Or(
                                        [
                                            new Ir.ObjectIs(new Ir.Reference(null, "who"), [CreatureType.Doctor], Tense: "Is"),
                                            new Ir.ObjectIs(new Ir.Reference(null, "who"), [CreatureType.Vehicle], Tense: "Is"),
                                            new Ir.HasKeywordsCondition(new Ir.Reference(null, "who"), ["Doctor's companion"])]))]),
                        Binding: "#1"))),
            new Ir.ChangeZone(new Ir.Reference("#1", "that card"), new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
