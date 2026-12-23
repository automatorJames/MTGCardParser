namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Ellywick Tumblestrum, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Ellywick Tumblestrum</exampledoc>
[Dependent]
public class EllywickTumblestrumEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you get an emblem with \"creatures you control have trample and haste and get +2/+2 for each differently named dungeon you've completed"];

    // Creates an emblem giving creatures you control trample, haste, and +2/+2 per differently named dungeon you've completed.
    public Ir.IrNode Means => new Ir.CreateEmblem(
        You,
        new Ir.StaticAbility(
            new Ir.Pump(
                new Ir.ObjectSelector(Ir.Quantifier.All, new([CardType.Creature], Controller: YouControl)),
                2,
                2,
                [new("Trample"), new("Haste")],
                PerEach: new Ir.Special("DifferentlyNamedDungeonsCompleted"))));
}
