namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Curse of Surveillance, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Curse of Surveillance</exampledoc>
/// <examplecapture>any number of target players other than that player each draw cards equal to the number of curses attached to that player</examplecapture>
[Dependent]
public class CurseOfSurveillanceEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["any number of target players other than that player each draw cards equal to the number of curses attached to that player"];

    // Any number of target players other than the enchanted player each draw a card for each curse attached to the enchanted player.
    public Ir.IrNode Means => new Ir.Draw(
        new Ir.ObjectSelector(
            Ir.Quantifier.Target,
            new([PlayerIdentity.Player], With: [new Ir.Related(Ir.Relation.OtherThan, Player(Ir.PlayerKind.EnchantedPlayer))]),
            new Ir.Special("AnyNumber"),
            Binding: "#1"),
        new Ir.CountOf(
            new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([CreatureType.Curse], With: [new Ir.Related(Ir.Relation.AttachedTo, Player(Ir.PlayerKind.EnchantedPlayer))]))));
}
