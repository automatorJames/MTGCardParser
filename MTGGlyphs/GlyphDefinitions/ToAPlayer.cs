namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Whom something is done to: "to a player", "to an opponent", "to you".</summary>
/// <exampledoc>Dragonborn Champion</exampledoc>
/// <examplecapture>to a player</examplecapture>
[Dependent]
public class ToAPlayer : Glyph
{
    public override Nib[] Nibs => ["to", Prop(Player)];

    public WhichPlayer Player { get; set; }
}
