namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Angelic Aberration, held whole with what it means.</summary>
/// <exampledoc>Angelic Aberration</exampledoc>
[WholeLine]
public class AngelicAberrationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, sacrifice any number of creatures each with base power or toughness 1 or less. create that many 4/4 colorless eldrazi angel creature tokens with flying and vigilance"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Sacrifice(
                You,
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [CardType.Creature],
                        Controller: YouControl,
                        With: [new Ir.CharacteristicBound(["BasePower", "BaseToughness"], 1, Ir.Comparison.LessOrEqual)]),
                    new Ir.Special("AnyNumber"))),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Creature"],
                    ["Eldrazi", "Angel"],
                    Power: 4,
                    Toughness: 4,
                    Keywords: [new("Flying"), new("Vigilance")]),
                new Ir.Special("ThatMany"))));
}
