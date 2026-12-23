namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of A Killer Among Us, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>A Killer Among Us</exampledoc>
[Fallback]
public class AKillerAmongUsRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice this enchantment, reveal the creature type you chose: if target attacking creature token is the chosen type, put three +1/+1 counters on it and it gains deathtouch until end of turn"];

    // Only an attacking token of the chosen type can be targeted, and the reveal is implicit.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.PutCounters(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        [CombatState.Attacking, TokenWord.Token],
                        With: [new Ir.OfChosen("OfTheChosenCreatureType")]),
                    Binding: "#1"),
                new("+1/+1", 3)),
            new Ir.Pump(
                new Ir.Reference("#1", "it"),
                Keywords: [new("Deathtouch")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
