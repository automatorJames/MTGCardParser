namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Luck Bobblehead, held whole with what it means.</summary>
/// <exampledoc>Luck Bobblehead</exampledoc>
[WholeLine]
public class LuckBobbleheadLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}, {t}: roll x six-sided dice, where x is the number of bobbleheads you control. create a tapped treasure token for each even result. if you rolled 6 exactly seven times, you win the game"];

    // Each die's own result.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"]), new Ir.TapSelf()],
        new Ir.LetVariable(
            Steps(
                new Ir.RollDice(You, new Ir.Variable("X"), 6),
                new Ir.CreateTokens(new Ir.TokenSpec(Tapped: true, Predefined: "Treasure"), new Ir.Special("EvenDieRolls")),
                new Ir.Conditional(
                    new Ir.CompareCount(new Ir.Special("SixesRolled"), Ir.Comparison.Equal, 7),
                    new Ir.GameOutcome(You, "Win"))),
            "X",
            new Ir.CountOf(new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Bobblehead], Controller: YouControl)))));
}
