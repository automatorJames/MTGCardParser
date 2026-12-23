namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Krark, the Thumbless, held whole with what it means.</summary>
/// <exampledoc>Krark, the Thumbless</exampledoc>
[WholeLine]
public class KrarkTheThumblessLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever you cast an instant or sorcery spell, flip a coin. if you lose the flip, return that spell to its owner's hand. if you win the flip, copy that spell, and you may choose new targets for the copy"];

    // Returned on a loss, copied on a win.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            You,
            new Ir.ObjectSelector(
                Ir.Quantifier.Any,
                new([Ir.ObjectKind.Spell], With: [new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery])]))),
        Steps(
            new Ir.FlipCoin(You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "LostFlip"),
                new Ir.ChangeZone(
                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])),
                    new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference(null, "its"))))),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "WonFlip"),
                new Ir.CopySpell(new Ir.ObjectSelector(Ir.Quantifier.Those, new([CopiedSpell.ThatSpell])), NewTargets: true))));
}
