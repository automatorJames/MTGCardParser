namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Trample's reminder text: "[it / this creature / a creature with trample / each of those creatures] can deal excess combat damage to the player or planeswalker it's attacking", or in the newer wording "the player it's attacking" (or "he's", "she's", "they're"). The subject is whichever creature the trample is on.</summary>
/// <exampledoc>Thundering Giant</exampledoc>
/// <examplecapture>it can deal excess combat damage to the player or planeswalker it's attacking</examplecapture>
public class TrampleItRule : Glyph
{
    public override Nib[] Nibs => [Prop(Tramplers), "can deal excess combat damage to the player", Alt("or planeswalker it's attacking", "it's attacking", "he's attacking", "she's attacking", "they're attacking")];

    public Subject Tramplers { get; set; }
}
