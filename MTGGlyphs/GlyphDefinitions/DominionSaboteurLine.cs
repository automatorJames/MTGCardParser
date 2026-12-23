namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Dominion Saboteur, held whole with what it means.</summary>
/// <exampledoc>Dominion Saboteur</exampledoc>
[WholeLine]
public class DominionSaboteurLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you may have this creature enter as a copy of any artifact or creature on the battlefield, except it isn't legendary. if you do, it enters with additional counters on it equal to the same number and kinds of counters the copied permanent has on it"];

    // The copied permanent's counters are among what it enters with.
    public Ir.IrNode Means => new Ir.EffectLine(
        new Ir.Optional(
            new Ir.BecomeCopy(
                ThisCard,
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Artifact, CardType.Creature], Zone: new("Battlefield"))),
                "EntersAs",
                Exceptions: [
                    new Ir.BecomesAspect(new Ir.Reference(null, "it"), [Supertype.Legendary], Negated: true),
                    new Ir.PutCounters(new Ir.Reference(null, "it"), new("ThatKind", new Ir.Special("ThatMany")))]),
            You));
}
