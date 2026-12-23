namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Something attacking a player: "a creature is attacking you".</summary>
/// <exampledoc>Swat Away</exampledoc>
/// <examplecapture>a creature is attacking you</examplecapture>
[Dependent]
public class IsAttackingPlayer : Glyph
{
    public override Nib[] Nibs => [Prop(Attacker), "is attacking", Prop(Player)];

    public IndefinitePermanent Attacker { get; set; }

    public WhichPlayer Player { get; set; }
}
