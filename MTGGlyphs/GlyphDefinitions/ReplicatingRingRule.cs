namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Replicating Ring, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Replicating Ring</exampledoc>
/// <examplecapture>then if it has eight or more night counters on it, remove all of them and create eight colorless snow artifact tokens named replicated ring with "{t}: add one mana of any color</examplecapture>
[Fallback]
public class ReplicatingRingRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["then if it has eight or more night counters on it, remove all of them and create eight colorless snow artifact tokens named replicated ring with \"{t}: add one mana of any color"];

    // The snow supertype of the tokens is not represented.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.HasCountersCondition(ThisCard, new("night", 8, Bound: "OrMore"), Tense: "Has"),
        Steps(
            new Ir.RemoveCounters(ThisCard, new("night", new Ir.Special("All"))),
            new Ir.CreateTokens(
                new Ir.TokenSpec(
                    ["Artifact"],
                    Colors: ["Colorless"],
                    Name: "Replicated Ring",
                    Abilities: [new Ir.ActivatedAbility([new Ir.TapSelf()], new Ir.AddMana([new Ir.ManaChoice(1, "AnyColor")]))]),
                8)));
}
