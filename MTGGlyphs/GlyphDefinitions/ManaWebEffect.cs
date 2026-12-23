namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Mana Web, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Mana Web</exampledoc>
/// <examplecapture>tap all lands that player controls that could produce any type of mana that land could produce</examplecapture>
[Dependent]
public class ManaWebEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["tap all lands that player controls that could produce any type of mana that land could produce"];

    // Lands of that land's controller that could produce a type of mana it could (Filters SharesCharacteristic ManaType, by their mana abilities).
    public Ir.IrNode Means => new Ir.Tap(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [CardType.Land],
                Controller: new(new Ir.PlayerSelector(Ir.PlayerKind.ControllerOf, new Ir.Reference("#1", "that land", "land"))),
                With: [new Ir.SharesCharacteristic("ManaType", new Ir.Reference("#1", "that land", "land"))]),
            Binding: "#2"));
}
