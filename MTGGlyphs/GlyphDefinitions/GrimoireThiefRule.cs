namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Grimoire Thief, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Grimoire Thief</exampledoc>
[Fallback]
public class GrimoireThiefRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["counter all spells with those names"];

    // Turn the cards exiled with it face up, then counter every spell sharing a name with one of them.
    public Ir.IrNode Means => new Ir.CounterSpell(
        new Ir.ObjectSelector(
            Ir.Quantifier.All,
            new(
                [Ir.ObjectKind.Spell],
                With: [
                    new Ir.Related(
                        Ir.Relation.SharesNameWith,
                        new Ir.ObjectSelector(
                            Ir.Quantifier.All,
                            new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)])))])));
}
