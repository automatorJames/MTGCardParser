namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Seasinger, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Seasinger</exampledoc>
[Dependent]
public class SeasingerEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target creature whose controller controls an island for as long as you control this creature and this creature remains tapped"];

    // Restores the island clause to the target.
    public Ir.IrNode Means => new Ir.GainControl(
        You,
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new(
                [CardType.Creature],
                With: [
                    new Ir.Satisfying(
                        new Ir.Controls(
                            new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference(null, "who")),
                            new Ir.ObjectSelector(Ir.Quantifier.Any, new([LandType.Island]))))])),
        new Ir.While(new Ir.And([new Ir.Controls(You, ThisCard), new Ir.ObjectIs(ThisCard, [TapState.Tapped], Tense: "Is")])));
}
