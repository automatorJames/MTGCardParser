namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A player tapping a permanent for mana, as the first half of a change to what it produces: "a player taps a nonbasic land for mana", "you tap a land you control for mana".</summary>
/// <exampledoc>Pale Moon</exampledoc>
/// <examplecapture>a player taps a nonbasic land for mana</examplecapture>
[Dependent]
public class PlayerTapsForMana : Glyph
{
    public override Nib[] Nibs => [Prop(Player), Pattern("taps?"), Prop(Permanent), "for mana"];

    public WhichPlayer Player { get; set; }

    public IndefinitePermanent Permanent { get; set; }
}
