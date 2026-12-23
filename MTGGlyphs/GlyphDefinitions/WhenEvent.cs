namespace MTGGlyphs.GlyphDefinitions;

/// <summary>One of the two events of an ability that triggers on either: "when you cast this spell" and "whenever this creature attacks".</summary>
/// <exampledoc>Eldrazi Repurposer</exampledoc>
/// <examplecapture>when you cast this spell</examplecapture>
[Dependent]
public class WhenEvent : Glyph
{
    public override Nib[] Nibs => [Alt("when", "whenever"), Prop(Event)];

    public OneOf<CastingThisSpell, DiscardingThisCard, EventSaid, PlayerEvent, DynamicGlyph> Event { get; set; }
}
