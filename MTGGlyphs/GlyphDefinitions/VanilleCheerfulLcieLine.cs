namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Vanille, Cheerful l'Cie, held whole with what it means.</summary>
/// <exampledoc>Vanille, Cheerful l'Cie // Ragnarok, Divine Deliverance</exampledoc>
[WholeLine]
public class VanilleCheerfulLcieLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of your first main phase, if you both own and control vanille and a creature named fang, fearless l'cie, you may pay {3}{b}{g}. if you do, exile them, then meld them into ragnarok, divine deliverance"];

    // Pay {3}{b}{g} to meld with Fang.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("FirstMainPhase", "Beginning", You)),
        Steps(
            new Ir.Optional(new Ir.PayCost(new Ir.PayMana(["{3}", "{b}", "{g}"]), You), You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Meld(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: new(You, "BothOwnAndControl"),
                            With: [new Ir.Named("fang, fearless l'cie")])),
                    "ragnarok, divine deliverance"))),
        new Ir.And(
            [
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(Controller: new(You, "BothOwnAndControl"), With: [new Ir.Related(Ir.Relation.Is, ThisCard)]))),
                new Ir.Controls(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new(
                            [CardType.Creature],
                            Controller: new(You, "BothOwnAndControl"),
                            With: [new Ir.Named("fang, fearless l'cie")])))]));
}
