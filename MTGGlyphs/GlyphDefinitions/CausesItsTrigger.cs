namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A creature setting off its own triggered ability by attacking or entering: "a creature you control attacking causes a triggered ability of that creature to trigger".</summary>
/// <exampledoc>Firebender Ascension</exampledoc>
/// <examplecapture>a creature you control attacking causes a triggered ability of that creature to trigger</examplecapture>
[Dependent]
public class CausesItsTrigger : Glyph
{
    public override Nib[] Nibs => [Prop(Creature), Alt("attacking", "entering under an opponent's control"), "causes a triggered ability of that creature to trigger"];

    public IndefinitePermanent Creature { get; set; }
}
