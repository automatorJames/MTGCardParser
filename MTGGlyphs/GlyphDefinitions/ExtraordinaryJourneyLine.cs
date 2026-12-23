namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Extraordinary Journey, held whole with what it means.</summary>
/// <exampledoc>Extraordinary Journey</exampledoc>
[WholeLine]
public class ExtraordinaryJourneyLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this enchantment enters, exile up to x target creatures. for each of those cards, its owner may play it for as long as it remains exiled"];

    // With two players, each owner is one of them.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Variable("X"), true, Binding: "#2")),
            new Ir.PlayCard(
                You,
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], Controller: new(You, "Own"))),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled")))),
            new Ir.PlayCard(
                Player(Ir.PlayerKind.AnyOpponent),
                new Ir.ObjectSelector(
                    Ir.Quantifier.Those,
                    new([Ir.ObjectKind.Card], Controller: new(Player(Ir.PlayerKind.AnyOpponent), "Own"))),
                Duration: new Ir.While(new Ir.Did(new Ir.Remains(ThisCard, "Exiled"))))));
}
