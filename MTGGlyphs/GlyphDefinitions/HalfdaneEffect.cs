namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Halfdane, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Halfdane</exampledoc>
/// <examplecapture>{this}'s base power and toughness become equal to the power and toughness of target creature other than {this} until the end of your next upkeep</examplecapture>
[Dependent]
public class HalfdaneEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => [Nib.This, "'s base power and toughness become equal to the power and toughness of target creature other than", Nib.This, "until the end of your next upkeep"];

    public Ir.IrNode Means => new Ir.Lasting(
        Steps(
            new Ir.SetStats(
                ThisCard,
                "Power",
                new Ir.CharacteristicOf(
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Other: true, Binding: "#1"),
                    "Power")),
            new Ir.SetStats(ThisCard, "Toughness", new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature"), "Toughness"))),
        new Ir.UntilPhase(new("Upkeep", Part: "End", Whose: You, Next: true)));
}
