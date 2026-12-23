namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Rise // Fall, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Rise // Fall</exampledoc>
[Fallback]
public class RiseRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["return target creature card from a graveyard and target creature on the battlefield to their owners' hands"];

    public Ir.IrNode Means => new Ir.SpellAbility(
        new Ir.ChangeZone(
            new Ir.Union(
                [
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([Ir.ObjectKind.Card], [CardType.Creature], Zone: new("Graveyard"))),
                    new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], Zone: new("Battlefield")))]),
            new("Hand", new Ir.PlayerSelector(Ir.PlayerKind.OwnerOf, new Ir.Reference("#1", "their")))));
}
