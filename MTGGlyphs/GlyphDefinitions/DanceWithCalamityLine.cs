namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dance with Calamity, held whole with what it means.</summary>
/// <exampledoc>Dance with Calamity</exampledoc>
[WholeLine]
public class DanceWithCalamityLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["shuffle your library. as many times as you choose, you may exile the top card of your library. if the total mana value of the cards exiled this way is 13 or less, you may cast any number of spells from among those cards without paying their mana costs"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(new Ir.Shuffle(You)),
            new Ir.SpellAbility(
                Steps(
                    new Ir.Optional(
                        Steps(
                            new Ir.Exile(
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Count,
                                    new([Ir.ObjectKind.Card], [Ir.Position.Top], Zone: new("Library", You)),
                                    1)),
                            new Ir.Repeat(new Ir.Special("AsManyTimesAsChosen"))),
                        You),
                    new Ir.Conditional(
                        new Ir.OutcomeCondition(You, "DidNot"),
                        new Ir.Conditional(
                            new Ir.CompareCount(
                                new Ir.TotalOf(
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.All,
                                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                                    "ManaValue"),
                                Ir.Comparison.LessOrEqual,
                                13),
                            new Ir.Optional(
                                new Ir.PlayCard(
                                    You,
                                    new Ir.ObjectSelector(
                                        Ir.Quantifier.Count,
                                        new(
                                            [Ir.ObjectKind.Card],
                                            [Not(CardType.Land)],
                                            With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)],
                                            Zone: new("Exile")),
                                        new Ir.Special("AnyNumber")),
                                    Free: true),
                                You)))))]);
}
