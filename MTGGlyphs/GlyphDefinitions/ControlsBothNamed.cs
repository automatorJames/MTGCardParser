namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two permanents by their names: "if you control artifacts named crown of empires and throne of empires, …".</summary>
/// <exampledoc>Scepter of Empires</exampledoc>
/// <examplecapture>you control artifacts named crown of empires and throne of empires</examplecapture>
[Dependent]
public class ControlsBothNamed : Glyph
{
    public override Nib[] Nibs => ["you control", Prop(Kind), Pattern("named (?!and )[a-z'-]+(?: (?!and )[a-z'-]+){1,5} and [a-z'-]+(?: [a-z'-]+){1,5}")];

    public PluralKind Kind { get; set; }
}
