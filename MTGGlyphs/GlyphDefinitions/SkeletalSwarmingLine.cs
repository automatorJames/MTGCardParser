namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Skeletal Swarming, held whole with what it means.</summary>
/// <exampledoc>Skeletal Swarming</exampledoc>
[WholeLine]
public class SkeletalSwarmingLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each skeleton you control has trample, attacks each combat if able, and gets +x/+0, where x is the number of other skeletons you control"];

    // Each skeleton attacks if able and gets +X/+0, X being the skeletons you control less itself.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.LetVariable(
            Steps(
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CreatureType.Skeleton], Controller: YouControl), Binding: "#1"),
                    Keywords: [new("Trample")]),
                new Ir.MustCombat(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CreatureType.Skeleton], Controller: YouControl), Binding: "#1"),
                    ["Attack"],
                    "EachCombat"),
                new Ir.Pump(
                    new Ir.ObjectSelector(Ir.Quantifier.Each, new([CreatureType.Skeleton], Controller: YouControl), Binding: "#1"),
                    new Ir.Variable("X"),
                    0)),
            "X",
            new Ir.Arithmetic(
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Skeleton], Controller: YouControl), Binding: "#2")),
                "Minus",
                1)));
}
