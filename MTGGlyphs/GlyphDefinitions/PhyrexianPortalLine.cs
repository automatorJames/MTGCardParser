namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Phyrexian Portal, held whole with what it means.</summary>
/// <exampledoc>Phyrexian Portal</exampledoc>
[WholeLine]
public class PhyrexianPortalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{3}: if your library has ten or more cards in it, target opponent looks at the top ten cards of your library and separates them into two face-down piles. exile one of those piles. search the other pile for a card, put it into your hand, then shuffle the rest of that pile into your library"];

    // The opponent splits your top ten; exile one pile, tutor from the other.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{3}"])],
        new Ir.Conditional(
            new Ir.CountCondition(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Card], Zone: new("Library", You))),
                Ir.Comparison.GreaterOrEqual,
                10),
            Steps(
                new Ir.LookAt(
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1"),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        10)),
                new Ir.SeparateIntoPiles(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                        10),
                    2,
                    true,
                    new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#1")) { AllFaceDown = true },
                new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Pile]), 1)),
                new Ir.ChooseEffect(
                    You,
                    From: [
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [Ir.ObjectKind.Card],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#rest", "the other pile"))]),
                            1,
                            Binding: "#2")]),
                new Ir.ChangeZone(new Ir.Reference("#2", "it"), new("Hand", You)),
                new Ir.Shuffle(You))));
}
