namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Fire Nation Turret, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Fire Nation Turret</exampledoc>
/// <examplecapture>remove fifty charge counters from this artifact: it deals 50 damage to any target</examplecapture>
[TokenizationOrder(-1)]
public class FireNationTurretRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["remove fifty charge counters from this artifact: it deals 50 damage to any target"];

    public string Reads => "remove 50 charge counters from this artifact: it deals 50 damage to any target";
}
