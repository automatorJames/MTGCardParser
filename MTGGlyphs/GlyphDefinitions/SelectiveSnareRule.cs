namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Selective Snare, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Selective Snare</exampledoc>
[Fallback]
public class SelectiveSnareRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return x target creatures of the creature type of your choice to their owner's hand"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], With: [new Ir.OfChosen("OfTheCreatureTypeOfYourChoice")]),
                new Ir.Variable("X"),
                Binding: "#1"),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their")))));
}
