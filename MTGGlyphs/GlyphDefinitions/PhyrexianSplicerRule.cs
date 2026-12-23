namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific rules text of Phyrexian Splicer, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Phyrexian Splicer</exampledoc>
[Fallback]
public class PhyrexianSplicerRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}, {t}, choose flying, first strike, trample, or shadow: until end of turn, target creature with the chosen ability loses it and another target creature gains it"];

    // {2}, {T}, choose flying, first strike, trample, or shadow: until end of turn, target creature loses it and another target creature gains it.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}"]), new Ir.TapSelf()],
        Steps(
            new Ir.ChooseOption(
                You,
                [new("Flying", "Option"), new("First strike", "Option"), new("Trample", "Option"), new("Shadow", "Option")]),
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature]), Binding: "#1"),
                Keywords: [new("ChosenKeyword")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")),
                Remove: true),
            new Ir.Pump(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [CardType.Creature],
                        With: [new Ir.Related(Ir.Relation.OtherThan, new Ir.Reference("#1", "that creature"))])),
                Keywords: [new("ChosenKeyword")],
                Duration: new Ir.UntilPhase(new("EndOfTurn")))));
}
