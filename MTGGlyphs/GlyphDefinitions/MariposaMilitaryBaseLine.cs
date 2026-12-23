namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mariposa Military Base, held whole with what it means.</summary>
/// <exampledoc>Mariposa Military Base</exampledoc>
[WholeLine]
public class MariposaMilitaryBaseLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this land enter tapped. if you do, you get two rad counters"];

    // Handwritten: entering tapped is the choice; the rad counters come with it (as the shock lands' payment does)
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ReplacementAbility(
                new Ir.AsEventHappens(
                    new Ir.ObjectEvent(ThisCard, ["Enters"]),
                    new Ir.Optional(new Ir.PutCounters(You, new("rad", 2)), You))),
            new Ir.EffectLine(
                new Ir.Conditional(new Ir.OutcomeCondition(You, "Did"), new Ir.EntersBattlefield(ThisCard, ["Tapped"])))]);
}
