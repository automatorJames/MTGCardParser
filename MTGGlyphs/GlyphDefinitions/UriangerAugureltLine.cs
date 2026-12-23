namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Urianger Augurelt, held whole with what it means.</summary>
/// <exampledoc>Urianger Augurelt</exampledoc>
[WholeLine]
public class UriangerAugureltLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["play arcanum — {t}: until end of turn, you may play cards exiled with ", Nib.This, ". spells you cast this way cost {2} less to cast"];

    public Ir.IrNode Means => new Ir.LabeledAbility(
        "PlayArcanum",
        new Ir.ActivatedAbility(
            [new Ir.TapSelf()],
            Steps(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)], Zone: new("Exile"))),
                    Duration: new Ir.UntilPhase(new("EndOfTurn"))),
                new Ir.CostModification(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.All,
                        new(
                            [Ir.ObjectKind.Spell],
                            With: [new Ir.CastBy(You, "Cast", ThisTurn: true), new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])),
                    new(["{2}"]),
                    "Less",
                    "Cast"))));
}
