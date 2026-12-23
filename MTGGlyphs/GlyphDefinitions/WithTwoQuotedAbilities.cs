namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Two abilities in quotation marks: a token with "this token can't block" and "at the beginning of your upkeep, this token deals 1 damage to you."</summary>
/// <exampledoc>Relic Robber</exampledoc>
[Dependent]
public class WithTwoQuotedAbilities : Glyph
{
    public override Joiner Joiner => Joiner.None;
    public override Nib[] Nibs => ["with \"", Prop(First), "\" and \"", Prop(Second)];

    public DynamicGlyph First { get; set; }
    public DynamicGlyph Second { get; set; }
}
