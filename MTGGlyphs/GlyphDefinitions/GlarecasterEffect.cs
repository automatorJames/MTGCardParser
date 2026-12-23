namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Glarecaster, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Glarecaster</exampledoc>
[Dependent]
public class GlarecasterEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["the next time damage would be dealt to this creature and/or you this turn, that damage is dealt to any target instead"];

    // One-shot redirection shield on this creature and you, as Mirrorwood Treefolk's; it meets the whole next damage event (Game.DamageEvent).
    public Ir.IrNode Means => new Ir.Replacement(
        new Ir.WouldHappen(
            new Ir.Union([ThisCard, You], Ir.Connective.AndOr),
            new Ir.DealDamage(null, [new(null, new Ir.Union([ThisCard, You], Ir.Connective.AndOr))])),
        new Ir.DealDamage(
            null,
            [new(new Ir.Special("ThatMuch"), new Ir.ObjectSelector(Ir.Quantifier.Target, new([Ir.ObjectKind.Any])))]),
        new Ir.ThisTurn(),
        true);
}
