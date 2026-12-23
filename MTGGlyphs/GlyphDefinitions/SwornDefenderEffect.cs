namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Sworn Defender, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Sworn Defender</exampledoc>
/// <examplecapture>this creature's power becomes the toughness of target creature blocking or being blocked by this creature minus 1 until end of turn, and its toughness becomes 1 plus the power of that creature until end of turn</examplecapture>
[Dependent]
public class SwornDefenderEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["this creature's power becomes the toughness of target creature blocking or being blocked by this creature minus 1 until end of turn, and its toughness becomes 1 plus the power of that creature until end of turn"];

    // {1}: This creature's power becomes target blocking/blocked creature's toughness minus 1 and its toughness becomes 1 plus that creature's power until end of turn.
    public Ir.IrNode Means => new Ir.Pump(
        ThisCard,
        BaseStats: new(
            new Ir.Adjusted(
                new Ir.CharacteristicOf(
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Target,
                        new([CardType.Creature], With: [new Ir.InCombatWith(ThisCard)]),
                        Binding: "#1"),
                    "Toughness"),
                Adjustment: 1,
                Minus: true),
            new Ir.Adjusted(new Ir.CharacteristicOf(new Ir.Reference("#1", "that creature"), "Power"), Adjustment: 1)),
        Duration: new Ir.UntilPhase(new("EndOfTurn")));
}
