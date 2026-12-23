namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two things of different sorts one verb takes, as a permanent with cards elsewhere: "target creature and the top card of your library", "this artifact and your graveyard", "all creatures and graveyards", "two cards from your graveyard and this creature", "that card and the sacrificed card".</summary>
/// <exampledoc>Suspend Aggression</exampledoc>
/// <examplecapture>target nonland permanent and the top card of your library</examplecapture>
[Dependent]
public class ThingsTogether : Glyph
{
    public override Nib[] Nibs => [Prop(First), "and", Prop(Second)];

    public OneOfTheThings First { get; set; }

    public OneOfTheThings Second { get; set; }
}
