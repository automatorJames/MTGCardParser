namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Desynchronization, held as one literal for the game engine until the grammar models it (its IR is a line override).</summary>
/// <exampledoc>Desynchronization</exampledoc>
/// <examplecapture>return each nonland permanent that's not historic to its owner's hand</examplecapture>
[Fallback]
public class DesynchronizationRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return each nonland permanent that's not historic to its owner's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Each,
                new(
                    [CardType.Permanent],
                    [Not(CardType.Land), Not(CardType.Artifact), Not(Supertype.Legendary), Not(PermanentSubtype.Saga)]),
                Binding: "#1"),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))));
}
