namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vesuvan Shapeshifter, held whole with what it means.</summary>
/// <exampledoc>Vesuvan Shapeshifter</exampledoc>
[WholeLine]
public class VesuvanShapeshifterLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["as this creature enters or is turned face up, you may choose another creature on the battlefield. if you do, until this creature is turned face down, it becomes a copy of that creature, except it has \"at the beginning of your upkeep, you may turn this creature face down"];

    // As it enters or is turned face up, it may become a copy of another creature until turned face down, with an upkeep option to turn face down.
    public Ir.IrNode Means => new Ir.ReplacementAbility(
        new Ir.AsEventHappens(
            new Ir.ObjectEvent(ThisCard, ["EntersOrIsTurnedFaceUp"]),
            new Ir.Optional(
                new Ir.BecomeCopy(
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature]), Other: true),
                    "Becomes",
                    new Ir.UntilEvent(new Ir.ObjectEvent(ThisCard, ["IsTurnedFaceDown"])),
                    [
                        new Ir.GrantAbility(
                            new Ir.Reference(null, "it"),
                            new Ir.TriggeredAbility(
                                new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
                                new Ir.Optional(new Ir.TurnFace(ThisCard, "FaceDown"), You)))]),
                You)));
}
