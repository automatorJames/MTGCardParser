namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Wheel of Sun and Moon, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Wheel of Sun and Moon</exampledoc>
/// <examplecapture>if a card would be put into enchanted player's graveyard from anywhere, instead that card is revealed and put on the bottom of that player's library</examplecapture>
[Fallback]
public class WheelOfSunAndMoonRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if a card would be put into enchanted player's graveyard from anywhere, instead that card is revealed and put on the bottom of that player's library"];

    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.Replacement(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Card]), Binding: "#1"),
                ["IsPutIntoAGraveyardFromAnywhere"],
                ZoneOwner: Player(Ir.PlayerKind.EnchantedPlayer)),
            new Ir.Instead(
                Steps(
                    new Ir.Reveal(Player(Ir.PlayerKind.EnchantedPlayer), new Ir.Reference("#1", "that card", "card")),
                    new Ir.ChangeZone(
                        new Ir.Reference("#1", "that card", "card"),
                        new("Library", Player(Ir.PlayerKind.EnchantedPlayer), "Bottom"))))));
}
