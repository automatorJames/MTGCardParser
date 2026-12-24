namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Evelyn, the Covetous, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Evelyn, the Covetous</exampledoc>
/// <examplecapture>once each turn, you may play a card from exile with a collection counter on it if it was exiled by an ability you controlled, and you may spend mana as though it were mana of any color to cast it</examplecapture>
[Fallback]
public class EvelynTheCovetousRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["once each turn, you may play a card from exile with a collection counter on it if it was exiled by an ability you controlled, and you may spend mana as though it were mana of any color to cast it"];

    // Once each turn, a collected card an ability of yours exiled, with mana as any color.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.StaticAbility(
                new Ir.MayPlayFrom(
                    You,
                    [
                        new(
                            "Play",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.WithCounters(new("collection", 1)), new Ir.Related(Ir.Relation.ExiledWith, You)])))],
                    new("Exile"))),
            new Ir.ActivationLimits([new("OnceEachTurn")], true),
            new Ir.StaticAbility(
                new Ir.SpendManaAsThough(
                    You,
                    AsThough: "Color",
                    For: [
                        new(
                            "Cast",
                            new Ir.ObjectSelector(
                                Ir.Quantifier.All,
                                new([Ir.ObjectKind.Card], With: [new Ir.WithCounters(new("collection", 1))])))]))]);
}
