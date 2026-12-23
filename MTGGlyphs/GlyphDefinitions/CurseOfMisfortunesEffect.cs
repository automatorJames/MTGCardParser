namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Curse of Misfortunes, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Curse of Misfortunes</exampledoc>
/// <examplecapture>you may search your library for a curse card that doesn't have the same name as a curse attached to enchanted player, put it onto the battlefield attached to that player, then shuffle</examplecapture>
[Dependent]
public class CurseOfMisfortunesEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may search your library for a curse card that doesn't have the same name as a curse attached to enchanted player, put it onto the battlefield attached to that player, then shuffle"];

    // The different-name restriction on the searched curse is not enforced.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CreatureType.Curse],
                        With: [
                            new Ir.SharesCharacteristic(
                                "Name",
                                new Ir.ObjectSelector(
                                    Ir.Quantifier.Any,
                                    new(
                                        [Ir.ObjectKind.Permanent],
                                        [CreatureType.Curse],
                                        With: [new Ir.Related(Ir.Relation.AttachedTo, Player(Ir.PlayerKind.EnchantedPlayer))])),
                                true)],
                        Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield"),
                With: [
                    new Ir.Attach(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                        Player(Ir.PlayerKind.EnchantedPlayer))]),
            Ending: new Ir.Shuffle()),
        You);
}
