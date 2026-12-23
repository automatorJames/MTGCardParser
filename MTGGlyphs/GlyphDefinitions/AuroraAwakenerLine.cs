namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Aurora Awakener, held whole with what it means.</summary>
/// <exampledoc>Aurora Awakener</exampledoc>
[WholeLine]
public class AuroraAwakenerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["vivid — when this creature enters, reveal cards from the top of your library until you reveal x permanent cards, where x is the number of colors among permanents you control. put any number of those permanent cards onto the battlefield, then put the rest of the revealed cards on the bottom of your library in a random order"];

    // Reveal until as many permanent cards as your colors; put any number in, the rest on the bottom.
    public Ir.IrNode Means => new Ir.LabeledAbility(
        "Vivid",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
            Steps(
                new Ir.RevealUntil(
                    You,
                    "Reveal",
                    new("Library", You),
                    new Ir.PlayerAction(
                        You,
                        "Reveal",
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new([Ir.ObjectKind.Card], [CardType.Permanent]),
                            new Ir.DistinctCount(
                                "Colors",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new([CardType.Permanent], Controller: YouControl),
                                    Binding: "#2"))))),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CardType.Permanent],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card])))]),
                        new Ir.Special("AnyNumber")),
                    new("Battlefield")),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])),
                    new("Library", You, "Bottom", "RandomOrder")))));
}
