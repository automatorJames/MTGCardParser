namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Netherborn Altar, held whole with what it means.</summary>
/// <exampledoc>Netherborn Altar</exampledoc>
[WholeLine]
public class NetherbornAltarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{t}, put a soul counter on this artifact: put your commander into your hand from the command zone. then you lose 3 life for each soul counter on this artifact"];

    // Without a commander: read as "{t}, put a soul counter on this artifact: you lose 3 life for each soul counter on this artifact.".
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.TapSelf(), new Ir.ActionCost(new Ir.PutCounters(ThisCard, new("soul", 1)))],
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new([Ir.ObjectKind.Card], [new("Commander", Vocabulary: "PermanentDesignation")], Zone: new("Command", You))),
                new("Hand", You)),
            new Ir.LoseLife(
                You,
                new Ir.Product(
                    3,
                    new Ir.CountOf(
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new(
                                [Ir.ObjectKind.Counter],
                                [new("soul", Vocabulary: "CounterKind")],
                                With: [new Ir.Related(Ir.Relation.On, ThisCard)])))))));
}
