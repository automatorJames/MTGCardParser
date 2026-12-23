namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Old Man of the Sea, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Old Man of the Sea</exampledoc>
/// <examplecapture>gain control of target creature with power less than or equal to this creature's power for as long as this creature remains tapped and that creature's power remains less than or equal to this creature's power</examplecapture>
[Dependent]
public class OldManOfTheSeaEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["gain control of target creature with power less than or equal to this creature's power for as long as this creature remains tapped and that creature's power remains less than or equal to this creature's power"];

    public Ir.IrNode Means => new Ir.GainControl(
        You,
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([CardType.Creature], With: [new Ir.CharacteristicCompared("Power", Ir.Comparison.LessOrEqual, ThisCard, "Power")]),
            Binding: "#1"),
        new Ir.While(
            new Ir.And(
                [
                    new Ir.ObjectIs(ThisCard, [TapState.Tapped], Tense: "Is"),
                    new Ir.ThereAre(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Any,
                            new(
                                [CardType.Creature],
                                With: [
                                    new Ir.Related(Ir.Relation.Is, new Ir.Reference("#1", "that creature")),
                                    new Ir.CharacteristicCompared("Power", Ir.Comparison.LessOrEqual, ThisCard, "Power")])))])));
}
