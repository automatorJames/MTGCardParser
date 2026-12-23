namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Volo, Itinerant Scholar, held whole with what it means.</summary>
/// <exampledoc>Volo, Itinerant Scholar</exampledoc>
[Fallback]
public class VoloItinerantScholarRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when volo enters, create volo's journal, a legendary colorless book artifact token with hexproof and \"whenever you cast a creature spell, note one of its creature types that hasn't been noted for volo's journal"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Artifact"],
                ["Book"],
                Name: "Volo's Journal",
                Keywords: [new("Hexproof")],
                Abilities: [
                    new Ir.TriggeredAbility(
                        new Ir.SpellCastEvent(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new([Ir.ObjectKind.Spell], [CardType.Creature]),
                                Binding: "#1")),
                        new Ir.NoteCreatureType(new Ir.Reference("#1", "its")))],
                Legendary: true),
            1));
}
