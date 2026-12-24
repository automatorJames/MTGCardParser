namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hollow Marauder, held whole with what it means.</summary>
/// <exampledoc>Hollow Marauder</exampledoc>
[WholeLine]
public class HollowMarauderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, any number of target opponents each discard a card. for each of those opponents who didn't discard a card with mana value 4 or greater, draw a card"];

    // Two-player cheat: target opponent discards a card; draw a card if they didn't discard a card with mana value 4 or greater.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Discard(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([PlayerIdentity.Opponent]), new Ir.Special("AnyNumber"), Binding: "#2"),
                1),
            new Ir.Draw(
                You,
                new Ir.CountOf(
                    new Ir.PlayerSelector(
                        Ir.PlayerKind.EachOpponent,
                        Where: new Ir.CompareCount(
                            new Ir.CountOf(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.All,
                                    new(
                                        [Ir.ObjectKind.Card],
                                        With: [
                                            new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["Discarded"]), "ThisWay")),
                                            new Ir.CharacteristicBound(["ManaValue"], 4, Ir.Comparison.GreaterOrEqual)],
                                        Zone: new("Graveyard", new Ir.Reference(null, "who"))))),
                            Ir.Comparison.Less,
                            1))))));
}
