namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Light-Paws, Emperor's Voice, held whole with what it means.</summary>
/// <exampledoc>Light-Paws, Emperor's Voice</exampledoc>
[WholeLine]
public class LightPawsEmperorsVoiceLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an aura you control enters, if you cast it, you may search your library for an aura card with mana value less than or equal to that aura and with a different name than each aura you control, put that card onto the battlefield attached to light-paws, then shuffle"];

    // The different-name restriction is not enforced.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([CreatureType.Aura], Controller: YouControl), Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Optional(
            new Ir.SearchLibrary(
                You,
                "Library",
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new(
                            [Ir.ObjectKind.Card],
                            [CreatureType.Aura],
                            With: [
                                new Ir.CharacteristicBound(
                                    ["ManaValue"],
                                    new Ir.CharacteristicOf(new Ir.Reference("#1", "that aura"), "ManaValue"),
                                    Ir.Comparison.LessOrEqual),
                                new Ir.SharesCharacteristic(
                                    "Name",
                                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Aura], Controller: YouControl)),
                                    true)],
                            Zone: new("Library")),
                        1)],
                Placement: new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Card], [Ir.Provenance.Found])),
                    new("Battlefield"),
                    With: [new Ir.Attach(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), ThisCard)]),
                Ending: new Ir.Shuffle()),
            You),
        new Ir.WasCast(new Ir.Reference("#1", "it"), You));
}
