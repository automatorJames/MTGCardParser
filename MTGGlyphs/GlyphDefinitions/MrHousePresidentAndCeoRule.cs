namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mr. House, President and CEO, held whole with what it means.</summary>
/// <exampledoc>Mr. House, President and CEO</exampledoc>
[Fallback]
public class MrHousePresidentAndCeoRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: roll a six-sided die plus an additional six-sided die for each mana from treasures spent to activate this ability"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
        new Ir.RollDice(
            You,
            new Ir.Adjusted(
                new Ir.AmountOfManaSpent(
                    new Ir.SelfAbility(),
                    From: new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Treasure]))),
                Adjustment: 1),
            6));
}
