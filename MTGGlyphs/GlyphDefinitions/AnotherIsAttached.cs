namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"another aura is attached to enchanted creature".</summary>
/// <exampledoc>Face of Divinity</exampledoc>
/// <examplecapture>another aura is attached to enchanted creature</examplecapture>
[Dependent]
public class AnotherIsAttached : Glyph
{
    public override Nib[] Nibs => ["another", Prop(Kind), "is attached to", Prop(Host)];

    public PermanentKind Kind { get; set; }

    public EnchantedPermanent Host { get; set; }
}
