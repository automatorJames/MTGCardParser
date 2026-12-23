namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Resolute Archangel, held whole with what it means.</summary>
/// <exampledoc>Resolute Archangel</exampledoc>
[WholeLine]
public class ResoluteArchangelLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if your life total is less than your starting life total, it becomes equal to your starting life total"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.SetLifeTotal(You, new Ir.Special("StartingLifeTotal")),
        new Ir.CompareCount(new Ir.LifeTotal(You), Ir.Comparison.Less, new Ir.Special("StartingLifeTotal")));
}
