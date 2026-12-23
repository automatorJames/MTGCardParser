namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Changing whom a creature attacks: "reselect which player or permanent target attacking creature is attacking", "reselect which player or permanent that creature is attacking".</summary>
/// <exampledoc>Portal Mage</exampledoc>
/// <examplecapture>reselect which player or permanent target attacking creature is attacking</examplecapture>
public class ReselectAttacked : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["reselect which player or permanent", Prop(Attacker), "is attacking"];

    public PermanentPhrase Attacker { get; set; }
}
