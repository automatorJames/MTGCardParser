namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Lolth, Spider Queen, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Lolth, Spider Queen</exampledoc>
/// <examplecapture>you get an emblem with "whenever an opponent is dealt combat damage by one or more creatures you control, if that player lost less than 8 life this turn, they lose life equal to the difference</examplecapture>
[Dependent]
public class LolthSpiderQueenEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you get an emblem with \"whenever an opponent is dealt combat damage by one or more creatures you control, if that player lost less than 8 life this turn, they lose life equal to the difference"];

    // An emblem topping the opponent's life lost this turn up to 8 whenever your creatures deal them combat damage.
    public Ir.IrNode Means => new Ir.CreateEmblem(
        You,
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Any,
                    new([CardType.Creature], Controller: YouControl),
                    new Ir.Special("OneOrMore"),
                    Binding: "#1"),
                ["DealsCombatDamageToAPlayer"]),
            new Ir.Conditional(
                new Ir.CompareCount(
                    new Ir.DamageOrLifeTotal("Life", "Lost", new Ir.Reference(null, "that player"), "ThisTurn"),
                    Ir.Comparison.Less,
                    8),
                new Ir.LoseLife(
                    new Ir.Reference(null, "that player"),
                    new Ir.Arithmetic(
                        8,
                        "Minus",
                        new Ir.DamageOrLifeTotal("Life", "Lost", new Ir.Reference(null, "that player"), "ThisTurn"))))));
}
