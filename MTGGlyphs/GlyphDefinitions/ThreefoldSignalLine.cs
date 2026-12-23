namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Threefold Signal, held whole with what it means.</summary>
/// <exampledoc>Threefold Signal</exampledoc>
[WholeLine]
public class ThreefoldSignalLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each spell you cast that's exactly three colors has replicate {3}. (when you cast it, copy it for each time you paid its replicate cost. you may choose new targets for the copies. a copy of a permanent spell becomes a token"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.Pump(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Spell], [new("ExactlyThree", Vocabulary: "ColorCount")], With: [new Ir.CastBy(You, "Cast")])),
            Keywords: [new("Replicate", Cost: new Ir.PayMana(["{3}"]))]));
}
