namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Valgavoth, Terror Eater, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Valgavoth, Terror Eater</exampledoc>
[Fallback]
public class ValgavothTerrorEaterRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a card you didn't control would be put into an opponent's graveyard from anywhere, exile it instead"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], Controller: new(You, Negated: true)),
                    Binding: "#1"),
                ["IsPutIntoAGraveyardFromAnywhere"],
                ZoneOwner: Player(Ir.PlayerKind.AnyOpponent)),
            new Ir.Instead(new Ir.Exile(new Ir.Reference("#1", "it", "card")))));
}
