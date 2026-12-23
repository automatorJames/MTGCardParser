namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"At the beginning of that combat, untap all creatures you control": of the combat phase just added.</summary>
/// <exampledoc>Moraug, Fury of Akoum</exampledoc>
/// <examplecapture>at the beginning of that combat, untap all creatures you control</examplecapture>
public class AtThatCombat : Glyph
{
    public override Nib[] Nibs => ["at the beginning of that combat,", Prop(Effect)];

    public DynamicGlyph Effect { get; set; }
}
