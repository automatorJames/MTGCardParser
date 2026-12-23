namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Kodama of the East Tree, held whole with what it means.</summary>
/// <exampledoc>Kodama of the East Tree</exampledoc>
[Fallback]
public class KodamaOfTheEastTreeRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever another permanent you control enters, if it wasn't put onto the battlefield with this ability, you may put a permanent card with equal or lesser mana value from your hand onto the battlefield"];

    // The permanent put is marked with the Kodama whose ability put it.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Permanent], Controller: YouControl),
                Other: true,
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Optional(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Permanent],
                        With: [
                            new Ir.CharacteristicCompared(
                                "ManaValue",
                                Ir.Comparison.LessOrEqual,
                                new Ir.Reference("#1", "it"),
                                "ManaValue")],
                        Zone: new("Hand", You))),
                new("Battlefield")),
            You),
        new Ir.ObjectIs(new Ir.Reference("#1", "it"), [new("PutWithThis", "CardHistory")], true, "Is"));
}
