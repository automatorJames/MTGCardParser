namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hostile Negotiations, held whole with what it means.</summary>
/// <exampledoc>Hostile Negotiations</exampledoc>
[WholeLine]
public class HostileNegotiationsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["exile the top three cards of your library in a face-down pile, then exile the top three cards of your library in another face-down pile. look at the cards in each pile, then turn a pile of your choice face up. an opponent chooses one of those piles. put that pile into your hand and the other into your graveyard. you lose 3 life"];

    // Two piles of three; the opponent picks which you keep.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#pile1"),
                Manner: "FaceDown"),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    3,
                    Binding: "#pile2"),
                Manner: "FaceDown"),
            new Ir.ChoiceOf(
                [
                    new Ir.TurnFace(new Ir.Reference("#pile1", "that pile"), "FaceUp"),
                    new Ir.TurnFace(new Ir.Reference("#pile2", "that pile"), "FaceUp")]),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Pile], With: [new Ir.ChosenBy(Player(Ir.PlayerKind.AnyOpponent))]),
                    1),
                new("Hand", You)),
            new Ir.ChangeZone(new Ir.Reference("#rest", "the other"), new("Graveyard", You)),
            new Ir.LoseLife(You, 3)));
}
