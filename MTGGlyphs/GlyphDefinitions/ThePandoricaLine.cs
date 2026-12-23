namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of The Pandorica, held whole with what it means.</summary>
/// <exampledoc>The Pandorica</exampledoc>
[WholeLine]
public class ThePandoricaLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{1}{w}, {t}: untap another target nonland permanent, then it phases out. it can't phase in for as long as ", Nib.This, " remains tapped. when ", Nib.This, " becomes untapped or leaves the battlefield, that permanent phases in. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{1}", "{w}"]), new Ir.TapSelf()],
                Steps(
                    new Ir.Untap(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([CardType.Permanent], [Not(CardType.Land)]),
                            Other: true,
                            Binding: "#1")),
                    new Ir.Phasing(new Ir.Reference("#1", "it"), "Out"),
                    new Ir.CantPhase(
                        new Ir.Reference("#1", "it"),
                        "In",
                        new Ir.While(new Ir.ObjectIs(ThisCard, [TapState.Tapped], Tense: "Is"))),
                    new Ir.Lasting(
                        new Ir.Delayed(
                            new Ir.ObjectEvent(ThisCard, ["BecomesUntapped", "LeavesTheBattlefield"]),
                            new Ir.Phasing(new Ir.Reference("#1", "it"), "In")),
                        new Ir.UntilThisLeaves()))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
