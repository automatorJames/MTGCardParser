namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Cloud, Midgar Mercenary, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Cloud, Midgar Mercenary</exampledoc>
/// <examplecapture>as long as cloud is equipped, if a triggered ability of cloud or an equipment attached to it triggers, that ability triggers an additional time</examplecapture>
[Fallback]
public class CloudMidgarMercenaryRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as long as cloud is equipped, if a triggered ability of cloud or an equipment attached to it triggers, that ability triggers an additional time"];

    // AdditionalTriggers for Self or Equipment attached to Self while equipped (Game.TriggersAgainFor Union).
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.AdditionalTriggers(
            null,
            null,
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([new("Equipment", "ArtifactType")], With: [new Ir.Related(Ir.Relation.AttachedTo, ThisCard)]))],
                Ir.Connective.Or)),
        new Ir.ObjectIs(ThisCard, [PermanentDesignation.Equipped]));
}
