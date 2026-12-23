namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Shared Fate, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Shared Fate</exampledoc>
[Fallback]
public class SharedFateRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each player may look at cards they exiled with this enchantment, and they may play lands and cast spells from among those cards"];

    // Each player plays from among the cards they exiled with it.
    public Ir.IrNode Means => new Ir.StaticAbility(
        new Ir.MayPlayFrom(
            Player(Ir.PlayerKind.EachPlayer),
            [
                new("Play", new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Land]))),
                new("Cast", new Ir.ObjectSelector(Ir.Quantifier.All, new([Ir.ObjectKind.Spell])))],
            null,
            Among: new Ir.ObjectSelector(
                Ir.Quantifier.All,
                new([Ir.ObjectKind.Card], With: [new Ir.Related(Ir.Relation.ExiledWith, ThisCard)]))));
}
