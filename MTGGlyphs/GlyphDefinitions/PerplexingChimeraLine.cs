namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Perplexing Chimera, held whole with what it means.</summary>
/// <exampledoc>Perplexing Chimera</exampledoc>
[WholeLine]
public class PerplexingChimeraLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell, you may exchange control of this creature and that spell. if you do, you may choose new targets for the spell. (if the spell becomes a permanent, you control that permanent"];

    // Exchange control of this creature and the spell: nothing changes hands with one of them gone.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.SpellCastEvent(
            Player(Ir.PlayerKind.AnyOpponent),
            new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell]))),
        Steps(
            new Ir.Optional(
                new Ir.ExchangeControl([ThisCard, new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell]))]),
                You),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.Optional(new Ir.ChangeTargets(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Spell]))), You))));
}
