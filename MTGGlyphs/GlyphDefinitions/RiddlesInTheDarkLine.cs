namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Riddles in the Dark, held whole with what it means.</summary>
/// <exampledoc>Riddles in the Dark</exampledoc>
[WholeLine]
public class RiddlesInTheDarkLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["look at the top four cards of your library and separate them into a face-down pile and a face-up pile. an opponent chooses one of the piles. put that pile into your hand and the other into your graveyard"];

    // Literals RiddlesInTheDarkRule, RiddlesInTheDarkRule2; the face-down/face-up distinction is not represented.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.LookAt(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    4,
                    Binding: "#1")),
            new Ir.SeparateIntoPiles(new Ir.Reference("#1", "them"), 2, true, You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card])), new("Graveyard", You))));
}
