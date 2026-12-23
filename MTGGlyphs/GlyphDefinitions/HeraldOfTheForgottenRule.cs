namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Herald of the Forgotten, held whole with what it means.</summary>
/// <exampledoc>Herald of the Forgotten</exampledoc>
[Fallback]
public class HeraldOfTheForgottenRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when this creature enters, if you cast it, return any number of target permanent cards with cycling abilities from your graveyard to the battlefield"];

    // Sigardian Savior's if-you-cast-it return; 'cycling abilities' are cycling and its typecycling kin.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.WasCast(new Ir.Reference(null, "it"), You),
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        [CardType.Permanent],
                        With: [new Ir.HasKeywords(["Cycling", "Typecycling"])],
                        Zone: new("Graveyard", You)),
                    new Ir.Special("AnyNumber")),
                new("Battlefield"))),
        new Ir.WasCast(new Ir.Reference(null, "it"), You));
}
