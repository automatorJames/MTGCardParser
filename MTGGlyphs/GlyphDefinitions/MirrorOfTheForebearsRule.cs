namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Mirror of the Forebears, held whole with what it means.</summary>
/// <exampledoc>Mirror of the Forebears</exampledoc>
[Fallback]
public class MirrorOfTheForebearsRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}: until end of turn, this artifact becomes a copy of target creature you control of the chosen type, except it's an artifact in addition to its other types"];

    // As Saheeli, Sublime Artificer.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{1}"])],
        new Ir.BecomeCopy(
            ThisCard,
            new Ir.ObjectSelector(
                Ir.Quantifier.Target,
                new([CardType.Creature], Controller: YouControl, With: [new Ir.OfChosen("OfTheChosenType")]),
                Binding: "#2"),
            "Becomes",
            new Ir.UntilPhase(new("EndOfTurn")),
            [new Ir.Animate(new Ir.Reference(null, "it"), Types: ["Artifact"], InAddition: true)]));
}
