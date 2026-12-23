namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Mana in a player's pool: "unspent mana you have", "unspent green mana you have".</summary>
/// <exampledoc>Omnath, Locus of Mana</exampledoc>
/// <examplecapture>unspent green mana you have</examplecapture>
[Dependent]
public class UnspentManaHeld : Glyph
{
    public override Nib[] Nibs => ["unspent", Prop(Color), "mana you have"];

    [Optional]
    public ManaColor? Color { get; set; }
}
