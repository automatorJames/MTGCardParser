namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mr. House, President and CEO, held whole with what it means.</summary>
/// <exampledoc>Mr. House, President and CEO</exampledoc>
[WholeLine]
public class MrHousePresidentAndCeoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you roll a 4 or higher, create a 3/3 colorless robot artifact creature token. if you rolled 6 or higher, instead create that token and a treasure token"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PlayerEvent(You, "RollsOneOrMoreDice"),
        Steps(
            new Ir.CreateTokens(
                new Ir.TokenSpec(["Artifact", "Creature"], ["Robot"], Power: 3, Toughness: 3),
                new Ir.Special("RollsOfFourOrMore")),
            new Ir.CreateTokens(new Ir.TokenSpec(Predefined: "Treasure"), new Ir.Special("RollsOfSixOrMore"))));
}
