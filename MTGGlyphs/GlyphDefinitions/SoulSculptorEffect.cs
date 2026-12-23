namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Soul Sculptor, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Soul Sculptor</exampledoc>
[Dependent]
public class SoulSculptorEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["target creature becomes an enchantment and loses all abilities until a player casts a creature spell"];

    public Ir.IrNode Means => new Ir.Lasting(
        Steps(
            new Ir.Animate(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                Types: ["Enchantment"]),
            new Ir.LoseAllAbilities(new Ir.Reference("#1", "it", "creature"))),
        new Ir.UntilEvent(
            new Ir.SpellCastEvent(
                Player(Ir.PlayerKind.AnyPlayer),
                new Ir.ObjectSelector(Ir.Quantifier.Any, new([Ir.ObjectKind.Spell], [CardType.Creature])))));
}
