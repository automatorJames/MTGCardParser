namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Niv-Mizzet Reborn, held whole with what it means.</summary>
/// <exampledoc>Niv-Mizzet Reborn</exampledoc>
[WholeLine]
public class NivMizzetRebornLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when niv-mizzet enters, reveal the top ten cards of your library. for each color pair, choose a card that's exactly those colors from among them. put the chosen cards into your hand and the rest on the bottom of your library in a random order"];

    // A card of each color pair from the top ten into hand, the rest to the bottom.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Reveal(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    10,
                    Binding: "#9")),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [ManaColor.White, ManaColor.Blue, Not(ManaColor.Black), Not(ManaColor.Red), Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [ManaColor.White, Not(ManaColor.Blue), ManaColor.Black, Not(ManaColor.Red), Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [ManaColor.White, Not(ManaColor.Blue), Not(ManaColor.Black), ManaColor.Red, Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [ManaColor.White, Not(ManaColor.Blue), Not(ManaColor.Black), Not(ManaColor.Red), ManaColor.Green],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), ManaColor.Blue, ManaColor.Black, Not(ManaColor.Red), Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), ManaColor.Blue, Not(ManaColor.Black), ManaColor.Red, Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), ManaColor.Blue, Not(ManaColor.Black), Not(ManaColor.Red), ManaColor.Green],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), Not(ManaColor.Blue), ManaColor.Black, ManaColor.Red, Not(ManaColor.Green)],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), Not(ManaColor.Blue), ManaColor.Black, Not(ManaColor.Red), ManaColor.Green],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(ManaColor.White), Not(ManaColor.Blue), Not(ManaColor.Black), ManaColor.Red, ManaColor.Green],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You)),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#9", "them"))],
                        Zone: new("Library", You))),
                new("Library", You, "Bottom", "RandomOrder"))));
}
