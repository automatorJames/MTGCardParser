namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Mirror Match, held whole with what it means.</summary>
/// <exampledoc>Mirror Match</exampledoc>
[WholeLine]
public class MirrorMatchLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["for each creature attacking you or a planeswalker you control, create a token that's a copy of that creature and that's blocking that creature. exile those tokens at end of combat"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ForEachOf(
            Steps(
                new Ir.CreateTokens(new Ir.TokenCopy(new Ir.Reference(null, "it"), Blocking: new Ir.Reference(null, "it")), 1),
                new Ir.Delayed(
                    new Ir.PhaseEvent(new("EndOfCombatStep", "End")),
                    new Ir.Exile(new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Token]))))),
            new Ir.CountOf(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], With: [new Ir.InCombatWith(You, "Attacking")])))));
}
