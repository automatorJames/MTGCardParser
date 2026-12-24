namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Endless Detour, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Endless Detour</exampledoc>
/// <examplecapture>the owner of target spell, nonland permanent, or card in a graveyard puts it on their choice of the top or bottom of their library</examplecapture>
[Fallback]
public class EndlessDetourRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the owner of target spell, nonland permanent, or card in a graveyard puts it on their choice of the top or bottom of their library"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new(
                            [Ir.ObjectKind.Spell, CardType.Permanent],
                            With: [new Ir.QualifiedKind(CardType.Permanent, [Not(CardType.Land)])]),
                        Binding: "#1"),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Card], Zone: new("Graveyard")), Binding: "#1")],
                Ir.Connective.Or),
            new("Library", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "it")), "TopOrBottom")));
}
