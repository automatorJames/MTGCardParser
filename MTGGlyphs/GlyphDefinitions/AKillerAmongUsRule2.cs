namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of A Killer Among Us, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>A Killer Among Us</exampledoc>
[Fallback]
public class AKillerAmongUsRule2 : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["sacrifice this enchantment, reveal the creature type you chose: if target attacking creature token is the chosen type, put three +1/+1 counters on it and it gains deathtouch until end of turn"];

    // Any attacking creature token can be targeted; the type is only looked at as it resolves (ruling), and the reveal is implicit.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.ActionCost(new Ir.Sacrifice(You, ThisCard))],
        Steps(
            new Ir.Conditional(
                new Ir.IsKind(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], [CombatState.Attacking, TokenWord.Token]),
                        Binding: "#1"),
                    [CardType.Creature],
                    Qualified: new([CardType.Creature], With: [new Ir.OfChosen("OfTheChosenCreatureType")])),
                Steps(
                    new Ir.PutCounters(new Ir.Reference("#1", "it"), new("+1/+1", 3)),
                    new Ir.Pump(
                        new Ir.Reference("#1", "it"),
                        Keywords: [new("Deathtouch")],
                        Duration: new Ir.UntilPhase(new("EndOfTurn")))))));
}
