namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Xu-Ifit, Osteoharmonist, held whole with what it means.</summary>
/// <exampledoc>Xu-Ifit, Osteoharmonist</exampledoc>
[WholeLine]
public class XuIfitOsteoharmonistLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}: return target creature card from your graveyard to the battlefield. it's a skeleton in addition to its other types and has no abilities. activate only as a sorcery"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility(
                [new Ir.TapSelf()],
                Steps(
                    new Ir.ChangeZone(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.Target,
                            new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard", You)),
                            Binding: "#1"),
                        new("Battlefield")),
                    new Ir.BecomesAspect(new Ir.Reference("#1", "it", "creature"), [CreatureType.Skeleton], true, Verb: "IsA"),
                    new Ir.LoseAllAbilities(new Ir.Reference("#1", "it", "creature")))),
            new Ir.ActivationLimits([new("SorcerySpeed")])]);
}
