namespace MTGGlyphs.GlyphDefinitions;

/// <summary>An ability in quotes that a copy has after its other changes: "and it has '…'".</summary>
/// <exampledoc>Pirated Copy</exampledoc>
/// <examplecapture>and it has "whenever this creature or another creature with the same name deals combat damage to a player, you draw a card."</examplecapture>
[Dependent]
public class CopyQuotedTail : Glyph
{
    public override Nib[] Nibs => [Alt(", and it", "and it", ", and they", "and they", ", and the token", "and the token"), Prop(Grant)];

    public GrantsQuotedAbility Grant { get; set; }
}
