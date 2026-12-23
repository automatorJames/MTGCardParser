namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A spell or ability destroying a permanent or putting it into a graveyard: "a spell or ability an opponent controls destroys a noncreature permanent you control", "a spell or ability an opponent controls causes a land to be put into your graveyard from the battlefield".</summary>
/// <exampledoc>Karmic Justice</exampledoc>
/// <examplecapture>a spell or ability an opponent controls destroys a noncreature permanent you control</examplecapture>
[Dependent]
public class SpellOrAbilityRemoves : Glyph
{
    public override Nib[] Nibs => ["a spell or ability", Prop(Controller), Alt("destroys", "causes"), Prop(Permanent), Prop(Put)];

    public ControlledBy Controller { get; set; }
    public IndefinitePermanent Permanent { get; set; }
    [RegexPattern("to be put into your graveyard from the battlefield")]
    public bool Put { get; set; }
}
