namespace MTGGlyphs.GlyphDefinitions;

/// <summary>As many cards as an amount says from the top of a library: "cards equal to its mana value from the top of target player's library".</summary>
/// <exampledoc>Rakdos, the Muscle</exampledoc>
/// <examplecapture>cards equal to its mana value from the top of target player's library</examplecapture>
[Dependent]
public class EqualTopCards : Glyph
{
    public override Nib[] Nibs => ["cards", Prop(Amount), "from the top of", Prop(Whose), "library"];

    public EqualTo Amount { get; set; }

    public Owner Whose { get; set; }
}
