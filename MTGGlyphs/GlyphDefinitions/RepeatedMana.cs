namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A number of the same mana symbol: (add) "six {g}", "eight {c}".</summary>
/// <exampledoc>Castle Garenbrig</exampledoc>
/// <examplecapture>six {g}</examplecapture>
[Dependent]
public class RepeatedMana : Glyph
{
    public override Nib[] Nibs => [Prop(Count), Prop(Symbol)];

    public Quantity Count { get; set; }

    public ManaSymbol Symbol { get; set; }
}
