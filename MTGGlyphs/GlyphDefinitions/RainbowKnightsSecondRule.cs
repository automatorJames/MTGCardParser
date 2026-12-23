namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Rainbow Knights, held whole with what it means.</summary>
/// <exampledoc>Rainbow Knights</exampledoc>
[Fallback]
public class RainbowKnightsSecondRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when ", Nib.This, " comes into play, it gains protection from a random color permanently"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
                new Ir.ChooseEffect(You, ["Color"], AtRandom: true)),
            new Ir.StaticAbility(new Ir.Pump(ThisCard, Keywords: [new("Protection", Parameter: "the chosen color")]))]);
}
