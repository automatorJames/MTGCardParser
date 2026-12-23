namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Calamity, Galloping Inferno, held whole with what it means.</summary>
/// <exampledoc>Calamity, Galloping Inferno</exampledoc>
[WholeLine]
public class CalamityGallopingInfernoLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever calamity attacks while saddled, choose a nonlegendary creature that saddled it this turn and create a tapped and attacking token that's a copy of it. sacrifice that token at the beginning of the next end step. repeat this process once"];

    // Twice: a tapped attacking copy of a nonlegendary creature that saddled it this turn, sacrificed at the next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["Attacks"], While: new Ir.ObjectIs(ThisCard, [PermanentDesignation.Saddled])),
        Steps(
            new Ir.ChooseCards(
                You,
                1,
                new(),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        [Not(Supertype.Legendary)],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["SaddlesAMount"]), "ThisTurn"))]))),
            new Ir.CreateTokens(new Ir.TokenCopy(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), true, Attacking: true), 1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.Sacrifice(You, new Ir.Reference(null, "that token"))),
            new Ir.ChooseCards(
                You,
                1,
                new(),
                new Ir.ObjectSelector(
                    Ir.Quantifier.All,
                    new(
                        [CardType.Creature],
                        [Not(Supertype.Legendary)],
                        With: [new Ir.Satisfying(new Ir.Happened(new Ir.ObjectEvent(null, ["SaddlesAMount"]), "ThisTurn"))]))),
            new Ir.CreateTokens(new Ir.TokenCopy(new Ir.ObjectSelector(Ir.Quantifier.Those, new()), true, Attacking: true), 1),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Next: true)),
                new Ir.Sacrifice(You, new Ir.Reference(null, "that token")))));
}
