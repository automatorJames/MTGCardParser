namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Grist, the Hunger Tide, held whole with what it means.</summary>
/// <exampledoc>Grist, the Hunger Tide</exampledoc>
[Fallback]
public class GristTheHungerTideRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as grist isn't on the battlefield, it's a 1/1 insect creature in addition to its other types"];

    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.WhileElsewhere(new Ir.Animate(ThisCard, 1, 1, Subtypes: ["Insect"], Types: ["Creature"], InAddition: true)));
}
