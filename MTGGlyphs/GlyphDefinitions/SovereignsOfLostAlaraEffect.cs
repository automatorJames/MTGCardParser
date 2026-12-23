namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Sovereigns of Lost Alara, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sovereigns of Lost Alara</exampledoc>
/// <examplecapture>you may search your library for an aura card that could enchant that creature, put it onto the battlefield attached to that creature, then shuffle</examplecapture>
[Dependent]
public class SovereignsOfLostAlaraEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may search your library for an aura card that could enchant that creature, put it onto the battlefield attached to that creature, then shuffle"];

    // Search for an aura card that could enchant the attacking creature (Related CouldEnchant), put it onto the battlefield attached to it, then shuffle.
    public Ir.IrNode Means => new Ir.Optional(
        new Ir.SearchLibrary(
            You,
            "Library",
            [
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [CreatureType.Aura],
                        With: [new Ir.Related(Ir.Relation.CouldEnchant, new Ir.Reference("#1", "that creature", "creature"))],
                        Zone: new("Library")),
                    1)],
            Placement: new Ir.ChangeZone(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                new("Battlefield"),
                With: [
                    new Ir.Attach(
                        new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                        new Ir.Reference("#1", "that creature", "creature"))]),
            Ending: new Ir.Shuffle()),
        You);
}
