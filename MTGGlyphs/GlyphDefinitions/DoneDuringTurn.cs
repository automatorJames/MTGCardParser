namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something a player does, in somebody's turn only: "you sacrifice a permanent during your turn", "you draw a card during an opponent's turn".</summary>
/// <exampledoc>Tolls of War</exampledoc>
/// <examplecapture>you sacrifice a permanent during your turn</examplecapture>
[Dependent]
public class DoneDuringTurn : Glyph
{
    public override Nib[] Nibs => [Prop(Deed), Prop(During)];

    public DynamicGlyph Deed { get; set; }
    public DuringTurn During { get; set; }
}
