namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A trigger the mana carries, of whatever it pays for: "when you spend this mana to cast a spell or activate an ability, copy that spell or ability".</summary>
/// <exampledoc>Sunken Palace</exampledoc>
/// <examplecapture>when you spend this mana to cast a spell or activate an ability, copy that spell or ability</examplecapture>
public class ManaSpentOnEither : Glyph
{
    public override Nib[] Nibs => ["when you spend this mana to cast a spell or activate an ability,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
