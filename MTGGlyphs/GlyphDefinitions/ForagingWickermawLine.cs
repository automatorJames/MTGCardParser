namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Foraging Wickermaw, held whole with what it means.</summary>
/// <exampledoc>Foraging Wickermaw</exampledoc>
[WholeLine]
public class ForagingWickermawLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}: add one mana of any color. this creature becomes that color until end of turn. activate only once each turn"];

    // The color change is not represented.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{1}"])],
                Steps(
                    new Ir.BecomesAspect(
                        ThisCard,
                        [Ir.ChosenCharacteristic.ColorOfYourChoice],
                        Duration: new Ir.UntilPhase(new("EndOfTurn")),
                        Verb: "Becomes"),
                    new Ir.AddMana([new Ir.ManaChoice(1, "TheChosenColor")]))),
            new Ir.ActivationLimits([new("OnceEachTurn")])]);
}
