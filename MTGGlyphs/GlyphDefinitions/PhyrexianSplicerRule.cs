namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyrexian Splicer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phyrexian Splicer</exampledoc>
[Fallback]
public class PhyrexianSplicerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, choose flying, first strike, trample, or shadow: until end of turn, target creature with the chosen ability loses it and another target creature gains it"];

    // The ability is chosen as this is activated, before the targets, the first of which has it: a mode for each.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.ActivatedAbility([new Ir.PayMana(["{2}"]), new Ir.TapSelf()], new Ir.ChooseModes("One")),
            Moving("Flying"),
            Moving("FirstStrike"),
            Moving("Trample"),
            Moving("Shadow")]);

    static Ir.Mode Moving(string keyword) => new(
        Steps(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature], With: [new Ir.HasKeywords([keyword])]), Binding: "#1"),
                Keywords: [new(keyword)],
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                Remove: true),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "that creature"))])),
                Keywords: [new(keyword)],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
