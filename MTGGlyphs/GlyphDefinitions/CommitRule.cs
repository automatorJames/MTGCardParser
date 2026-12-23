namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Commit // Memory, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Commit // Memory</exampledoc>
[Fallback]
public class CommitRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put target spell or nonland permanent into its owner's library second from the top"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Spell, CardType.Permanent],
                    With: [new Ir.QualifiedKind(CardType.Permanent, [Not(CardType.Land)])]),
                Binding: "#1"),
            new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "its")), "Second")));
}
