namespace MTGGlyphs.GlyphDefinitions;

/// <summary>No extra turns for a player: "if an opponent would begin an extra turn, that player skips that turn instead".</summary>
/// <exampledoc>Stranglehold</exampledoc>
/// <examplecapture>if an opponent would begin an extra turn, that player skips that turn instead</examplecapture>
public class SkipsExtraTurns : Glyph
{
    public override Nib[] Nibs => ["if", Prop(Player), "would begin an extra turn, that player skips that turn instead"];

    public WhichPlayer Player { get; set; }
}
