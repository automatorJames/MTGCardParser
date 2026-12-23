namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Acidic Dagger, held whole with what it means.</summary>
/// <exampledoc>Acidic Dagger</exampledoc>
[WholeLine]
public class AcidicDaggerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{4}, {t}: whenever target creature deals combat damage to a non-wall creature this turn, destroy that non-wall creature. when the targeted creature leaves the battlefield this turn, sacrifice this artifact. activate only before blockers are declared"];

    // Turn-long triggers about the target: destroy non-wall creatures it deals combat damage to; sacrifice this if it leaves.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.PayMana(["{4}"]), new Ir.TapSelf()],
                new Ir.ChooseEffect(
                    You,
                    From: [new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1")])),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.Reference("#1", "the targeted creature", "creature"),
                    ["DealsCombatDamageToACreature"],
                    Only: "ThisTurn"),
                new Ir.Conditional(
                    new Ir.IsKind(new Ir.Reference(null, "that non-wall creature"), [CreatureType.Wall], true),
                    new Ir.Destroy(new Ir.Reference(null, "that non-wall creature")))),
            new Ir.TriggeredAbility(
                new Ir.ObjectEvent(
                    new Ir.Reference("#1", "the targeted creature", "creature"),
                    ["LeavesTheBattlefield"],
                    Only: "ThisTurn"),
                new Ir.Sacrifice(You, ThisCard)),
            new Ir.ActivationLimits([new("Before", new("DeclareBlockers"))])]);
}
