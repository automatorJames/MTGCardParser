namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Repeated Reverberation, held whole with what it means.</summary>
/// <exampledoc>Repeated Reverberation</exampledoc>
[WholeLine]
public class RepeatedReverberationLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when you next cast an instant spell, cast a sorcery spell, or activate a loyalty ability this turn, copy that spell or ability twice. you may choose new targets for the copies"];

    // One delayed trigger, the first of the three this turn: that spell, or the loyalty ability (the trigger's activated ability), copied twice with new targets.
    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.Delayed(
            new Ir.EitherEvent(
                [
                    new Ir.SpellCastEvent(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Instant])),
                        NextThisTurn: true),
                    new Ir.SpellCastEvent(
                        You,
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Sorcery])),
                        NextThisTurn: true),
                    new Ir.PlayerAction(
                        You,
                        "Activate",
                        new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Ability], [AbilityKindWord.Loyalty])))]),
            new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([new("SpellOrAbility", "CopiedSpell")])), 2, true)));
}
