namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Raise the Draugr, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Raise the Draugr</exampledoc>
/// <examplecapture>• return two target creature cards that share a creature type from your graveyard to your hand</examplecapture>
[TokenizationOrder(-9)]
public class RaiseTheDraugrRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["• return two target creature cards that share a creature type from your graveyard to your hand"];

    // Raise the Draugr's mode, word for word.
    public Ir.IrNode Means => new Ir.Mode(
        new Ir.ChangeZone(
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new(
                    [Ir.ObjectKind.Card],
                    [CardType.Creature],
                    With: [new Ir.SharesCharacteristic("CreatureType", new Ir.Reference(null, "each other"))],
                    Zone: new("Graveyard", You)),
                2),
            new("Hand", You)));
}
