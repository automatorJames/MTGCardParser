namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Frantic Scapegoat, held whole with what it means.</summary>
/// <exampledoc>Frantic Scapegoat</exampledoc>
[WholeLine]
public class FranticScapegoatLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever one or more other creatures you control enter, if this creature is suspected, you may suspect one of the other creatures. if you do, this creature is no longer suspected"];

    // If suspected, you may suspect one of the entering creatures; if you do, this one is no longer suspected.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([CardType.Creature], Controller: YouControl),
                new Ir.Special("OneOrMore"),
                Other: true,
                Binding: "#1"),
            ["EntersTheBattlefield"]),
        new Ir.Conditional(
            new Ir.ObjectIs(ThisCard, [PermanentDesignation.Suspected], Tense: "Is"),
            Steps(
                new Ir.Optional(
                    new Ir.KeywordAction(
                        [new("Suspect")],
                        Objects: new Ir.ObjectSelector(
                            Ir.Quantifier.Count,
                            new(
                                [CardType.Creature],
                                With: [new Ir.Related(Ir.Relation.Among, new Ir.Reference("#1", "the other creatures", "creature"))]),
                            1)),
                    You),
                new Ir.Conditional(
                    new Ir.OutcomeCondition(You, "Did"),
                    new Ir.BecomesAspect(ThisCard, [PermanentDesignation.Suspected], Negated: true, Verb: "Becomes")))));
}
