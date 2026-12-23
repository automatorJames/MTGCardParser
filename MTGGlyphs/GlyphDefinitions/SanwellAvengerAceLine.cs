namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sanwell, Avenger Ace, held whole with what it means.</summary>
/// <exampledoc>Sanwell, Avenger Ace</exampledoc>
[WholeLine]
public class SanwellAvengerAceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever sanwell becomes tapped, exile the top six cards of your library. you may cast a vehicle or artifact creature spell from among them. then put the rest on the bottom of your library in a random order"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["BecomesTapped"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                    6)),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([CardType.Creature, CreatureType.Vehicle], [CardType.Artifact, FromAmongCards.AmongThem]),
                        1)),
                You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Rest, new([Ir.ObjectKind.Card], [LeftoverCards.TheRest])),
                new("Library", You, "Bottom", "RandomOrder"))));
}
