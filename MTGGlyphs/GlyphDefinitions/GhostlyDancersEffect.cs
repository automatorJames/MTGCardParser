namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ghostly Dancers, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ghostly Dancers</exampledoc>
[Dependent]
public class GhostlyDancersEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return an enchantment card from your graveyard to your hand or unlock a locked door of a room you control"];

    // One of the two; the door is a locked door of one Room you control.
    public Ir.IrNode Means => new Ir.ChoiceOf(
        [
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([Ir.ObjectKind.Card], [CardType.Enchantment], Zone: new("Graveyard", You))),
                new("Hand", You)),
            new Ir.UnlockDoors(new Ir.ObjectSelector(Ir.Quantifier.All, new([PermanentSubtype.Room], Controller: YouControl)))]);
}
