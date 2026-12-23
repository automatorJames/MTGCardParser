namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Serene Sleuth, held whole with what it means.</summary>
/// <exampledoc>Serene Sleuth</exampledoc>
[WholeLine]
public class SereneSleuthLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, investigate for each goaded creature you control. then each creature you control is no longer goaded"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        Steps(
            new Ir.ForEachOf(
                new Ir.KeywordAction([new("Investigate")]),
                new Ir.CountOf(
                    new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], [PermanentDesignation.Goaded], YouControl)))),
            new Ir.BecomesAspect(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                [PermanentDesignation.Goaded],
                Negated: true)));
}
