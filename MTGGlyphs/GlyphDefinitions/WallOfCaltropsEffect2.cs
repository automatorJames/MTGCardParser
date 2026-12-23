namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Wall of Caltrops, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wall of Caltrops</exampledoc>
/// <examplecapture>if at least one other wall creature is blocking that creature and no non-wall creatures are blocking that creature, this creature gains banding until end of turn</examplecapture>
[Dependent]
public class WallOfCaltropsEffect2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if at least one other wall creature is blocking that creature and no non-wall creatures are blocking that creature, this creature gains banding until end of turn"];

    // Banding for the turn when it blocks alongside only other walls.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.And(
            [
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                [CreatureType.Wall],
                                With: [new Ir.InCombatWith(new Ir.Reference("#2", "that creature"), "Blocking")]),
                            Other: true)),
                    Ir.Comparison.GreaterOrEqual,
                    1),
                new Ir.CompareCount(
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [CardType.Creature],
                                [Not(CreatureType.Wall)],
                                With: [new Ir.InCombatWith(new Ir.Reference("#2", "that creature"), "Blocking")]))),
                    Ir.Comparison.Equal,
                    0)]),
        new Ir.Pump(ThisCard, Keywords: [new("Banding")], Duration: new Ir.UntilPhase(new("EndOfTurn"))));
}
