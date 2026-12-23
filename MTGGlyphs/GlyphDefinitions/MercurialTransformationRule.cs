namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Mercurial Transformation, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mercurial Transformation</exampledoc>
/// <examplecapture>until end of turn, target nonland permanent loses all abilities and becomes your choice of a blue frog creature with base power and toughness 1/1 or a blue octopus creature with base power and toughness 4/4</examplecapture>
[Fallback]
public class MercurialTransformationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["until end of turn, target nonland permanent loses all abilities and becomes your choice of a blue frog creature with base power and toughness 1/1 or a blue octopus creature with base power and toughness 4/4"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Lasting(
            Steps(
                new Ir.LoseAllAbilities(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Permanent], [Not(CardType.Land)]),
                        Binding: "#1")),
                new Ir.ChoiceOf(
                    [
                        new Ir.Animate(
                            new Ir.Reference("#1", "it"),
                            Colors: ["Blue"],
                            Subtypes: ["Frog"],
                            Types: ["Creature"],
                            BaseStats: new(1, 1)),
                        new Ir.Animate(
                            new Ir.Reference("#1", "it"),
                            Colors: ["Blue"],
                            Subtypes: ["Octopus"],
                            Types: ["Creature"],
                            BaseStats: new(4, 4))])),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
