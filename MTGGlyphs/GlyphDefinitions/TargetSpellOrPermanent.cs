namespace MTGGlyphs.GlyphDefinitions;

/// <summary>"target spell or permanent", "target spell or creature", "target spell or permanent with mana value 1 or greater", "target spell or nonland permanent an opponent controls": a target that may be on the stack or on the battlefield. The qualifiers and the controller read on the spell too (a spell is never a land, and its controller is the one who cast it).</summary>
/// <exampledoc>Chaoslace</exampledoc>
/// <examplecapture>target spell or permanent</examplecapture>
[Dependent]
public class TargetSpellOrPermanent : Glyph
{
    public override Nib[] Nibs => ["target spell or", Prop(Qualifiers), Prop(Kind), Prop(Controller), Prop(With)];

    [Optional]
    public OneOf<ManyOf<TargetQualifier>, QualifierWords> Qualifiers { get; set; }
    [Referent]
    public CardType Kind { get; set; }
    [Optional]
    public ControlledBy Controller { get; set; }
    [Optional]
    public WithQualifier With { get; set; }
}
