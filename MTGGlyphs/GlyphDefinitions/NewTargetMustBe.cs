namespace MTGGlyphs.GlyphDefinitions;

/// <summary>What the new target of a spell or ability just aimed anew has to be: "the new target must be a player", "the new target must be a creature".</summary>
/// <exampledoc>Rebound</exampledoc>
/// <examplecapture>the new target must be a player</examplecapture>
public class NewTargetMustBe : Glyph, IConjoinedPredicate, IPredicate
{
    public override Nib[] Nibs => ["the new target must be", Prop(Target)];

    public OneOf<IndefinitePermanent, WhichPlayer?> Target { get; set; }
}
