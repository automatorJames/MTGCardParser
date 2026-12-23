namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Sakashima the Impostor, held whole with what it means.</summary>
/// <exampledoc>Sakashima the Impostor</exampledoc>
[WholeLine]
public class SakashimaTheImpostorLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have ", Nib.This, " enter as a copy of any creature on the battlefield, except its name is ", Nib.This, ", it's legendary in addition to its other types, and it has \"{2}{u}{u}: return ", Nib.This, " to its owner's hand at the beginning of the next end step"];

    // Enters as a copy of a creature but keeps its name, is legendary, and has {2}{U}{U}: back to hand at the next end step.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Zone: new("Battlefield"))),
                "EntersAs",
                Exceptions: [
                    new Ir.KeepsName(),
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], true),
                    new Ir.GrantAbility(
                        new Ir.Reference(null, "it"),
                        new Ir.ActivatedAbility(
                            [new Ir.PayMana(["{2}", "{u}", "{u}"])],
                            new Ir.Delayed(
                                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                                new Ir.ChangeZone(
                                    ThisCard,
                                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its")))))))]),
            You));
}
