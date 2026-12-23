namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Iridescent Hornbeetle, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Iridescent Hornbeetle</exampledoc>
/// <examplecapture>create a 1/1 green insect creature token for each +1/+1 counter you've put on creatures under your control this turn</examplecapture>
[Dependent]
public class IridescentHornbeetleEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create a 1/1 green insect creature token for each +1/+1 counter you've put on creatures under your control this turn"];

    // The +1/+1 counters you put this turn on creatures you control.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(["Creature"], ["Insect"], ["Green"], 1, 1),
        new Ir.CountOf(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new(
                    [Ir.ObjectKind.Counter],
                    [new("+1/+1", Vocabulary: "CounterKind"), new("PutThisTurn", Vocabulary: "History")],
                    With: [
                        new Ir.Related(
                            Ir.Relation.On,
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)))]))));
}
