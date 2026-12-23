namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Inversion Behemoth, held whole with what it means.</summary>
/// <exampledoc>Inversion Behemoth</exampledoc>
[Fallback]
public class InversionBehemothRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["at the beginning of combat on your turn, switch the power and toughness of each of any number of target creatures until end of turn"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.PhaseEvent(new("CombatPhase", "Beginning", You)),
        new Ir.SwitchStats(
            new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), new Ir.Special("AnyNumber")),
            new Ir.UntilPhase(new("EndOfTurn"))));
}
