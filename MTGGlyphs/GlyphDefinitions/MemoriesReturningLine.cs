namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Memories Returning, held whole with what it means.</summary>
/// <exampledoc>Memories Returning</exampledoc>
[WholeLine]
public class MemoriesReturningLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["reveal the top five cards of your library. put one of them into your hand. then choose an opponent. they put one on the bottom of your library. then you put one into your hand. then they put one on the bottom of your library. put the other into your hand"];

    // Alternate picks off the top five: yours to hand, theirs to the bottom (which with fewer than five is among the top ones still).
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    5)),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                        5))]),
                        1,
                        Binding: "#a")]),
            new Ir.ChangeZone(new Ir.Reference("#a", "that card"), new("Hand", You)),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                        4))]),
                        1,
                        Binding: "#b")]),
            new Ir.ChangeZone(new Ir.Reference("#b", "that card"), new("Library", You, "Bottom")),
            new Ir.ChooseEffect(
                You,
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                        3)),
                                new Ir.NotAmong(new Ir.Reference("#b", "that card"))]),
                        1,
                        Binding: "#c")]),
            new Ir.ChangeZone(new Ir.Reference("#c", "that card"), new("Hand", You)),
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.AnyOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            With: [
                                new Ir.Related(
                                    Ir.Relation.Among,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                        2)),
                                new Ir.NotAmong(new Ir.Reference("#b", "that card"))]),
                        1,
                        Binding: "#d")]),
            new Ir.ChangeZone(new Ir.Reference("#d", "that card"), new("Library", You, "Bottom")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Ir.Position.Top],
                        With: [new Ir.NotAmong(new Ir.Reference("#b", "that card")), new Ir.NotAmong(new Ir.Reference("#d", "that card"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You))));
}
