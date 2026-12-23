namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Supper for Spiders, held whole with what it means.</summary>
/// <exampledoc>Supper for Spiders</exampledoc>
[WholeLine]
public class SupperForSpidersLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["put onto the battlefield under your control all creature cards in your opponents' graveyards that were put there from the battlefield this turn. they are food artifacts with \"{2}, {t}, sacrifice this artifact: you gain 3 life.\" (they lose all other types and subtypes"];

    public override Joiner Joiner => Joiner.None;

    // Creature cards of opponents' that died this turn return under your control as Food artifacts.
    public Ir.IrNode Means => new Ir.SpellAbility(
        Steps(
            new Ir.ChangeZone(
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["PutThereFromTheBattlefield"]), "ThisTurn"))],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.EachOpponent)))),
                new("Battlefield"),
                UnderControlOf: You),
            new Ir.Animate(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), Subtypes: ["Food"], Types: ["Artifact"]),
            new Ir.GrantAbility(
                new Ir.ObjectSelector(Ir.Quantifier.Those, new()),
                new Ir.ActivatedAbility(
                    [new Ir.PayMana(["{2}"]), new Ir.TapSelf(), new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
                    new Ir.GainLife(You, 3)))));
}
