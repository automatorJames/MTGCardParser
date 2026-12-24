namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Determined Iteration, held whole with what it means.</summary>
/// <exampledoc>Determined Iteration</exampledoc>
[WholeLine]
public class DeterminedIterationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, populate. the token created this way gains haste. sacrifice it at the beginning of the next end step. (to populate, create a token that's a copy of a creature token you control"];

    // Populate, then Cogwork Assembler's the-token-gains-haste and a sacrifice of it at the next end step.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            new Ir.KeywordAction([new("Populate")]),
            new Ir.Pump(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token])), Keywords: [new("Haste")]),
            new Ir.Delayed(
                new Ir.PhaseEvent(new("EndStep", "Beginning", Player(Ir.PlayerKind.ThatPlayer), true)),
                new Ir.Sacrifice(You, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))));
}
