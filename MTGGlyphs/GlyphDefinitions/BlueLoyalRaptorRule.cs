namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Blue, Loyal Raptor, held whole with what it means.</summary>
/// <exampledoc>Blue, Loyal Raptor</exampledoc>
[Fallback]
public class BlueLoyalRaptorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each kind of counter on ", Nib.This, ", each other dinosaur you control enters with a counter of that kind on it"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.EntersBattlefield(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new([CreatureType.Dinosaur], Controller: YouControl),
                Other: true,
                Binding: "#1"),
            With: [new Ir.AddCounterOfEachKind(null, Among: ThisCard)]));
}
