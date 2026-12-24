namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Tenth District Hero, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Tenth District Hero</exampledoc>
/// <examplecapture>if this creature is a detective, it becomes a legendary creature named mileva, the stalwart, it has base power and toughness 5/5, and it gains "other creatures you control have indestructible</examplecapture>
[Dependent]
public class TenthDistrictHeroEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["if this creature is a detective, it becomes a legendary creature named mileva, the stalwart, it has base power and toughness 5/5, and it gains \"other creatures you control have indestructible"];

    // Mileva: a legendary 5/5 granting the rest indestructible, if a detective.
    public Ir.IrNode Means => new Ir.Conditional(
        new Ir.IsKind(ThisCard, [CreatureType.Detective]),
        Steps(
            new Ir.BecomeCopy(ThisCard, ThisCard, "Becomes", Exceptions: [new Ir.KeepsName("Mileva, the Stalwart")]),
            new Ir.BecomesAspect(ThisCard, [Supertype.Legendary], true, Verb: "Is"),
            new Ir.Animate(ThisCard, BaseStats: new(5, 5), InAddition: true),
            new Ir.GrantAbility(
                ThisCard,
                new Ir.StaticAbility(
                    new Ir.Pump(
                        new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl), Other: true),
                        Keywords: [new("Indestructible")])))));
}
