namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Summon: Valefor, held whole with what it means.</summary>
/// <exampledoc>Summon: Valefor</exampledoc>
[WholeLine]
public class SummonValeforLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["i — sonic wings — each opponent chooses a creature with the greatest mana value among creatures they control. return those creatures to their owners' hands"];

    public Ir.IrNode Means => new Ir.ChapterAbility(
        [1],
        Steps(
            new Ir.ChooseEffect(
                Player(Ir.PlayerKind.EachOpponent),
                From: [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: new(new Ir.Reference(null, "they")),
                            With: [
                                new Ir.HasExtreme(
                                    "ManaValue",
                                    "Greatest",
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([CardType.Creature], Controller: new(new Ir.Reference(null, "they")))))]),
                        Binding: "#1")]),
            new Ir.ChangeZone(
                new Ir.Reference("#1", "those creatures", "creature"),
                new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "their"))))));
}
