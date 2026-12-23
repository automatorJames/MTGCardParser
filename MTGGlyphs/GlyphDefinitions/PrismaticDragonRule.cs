namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Prismatic Dragon, held whole with what it means.</summary>
/// <exampledoc>Prismatic Dragon</exampledoc>
[Fallback]
public class PrismaticDragonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["during your upkeep, ", Nib.This, " becomes a random color permanently"];

    // Permanently: the color last chosen.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                new Ir.ChooseEffect(You, ["Color"], AtRandom: true)),
            new Ir.StaticAbility(new Ir.BecomesAspect(ThisCard, [TypeDesignation.ChosenColor], Verb: "Is"))]);
}
