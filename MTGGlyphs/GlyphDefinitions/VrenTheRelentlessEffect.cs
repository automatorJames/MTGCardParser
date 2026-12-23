namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Vren, the Relentless, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Vren, the Relentless</exampledoc>
/// <examplecapture>create x 1/1 black rat creature tokens with "this token gets +1/+1 for each other rat you control," where x is the number of creatures that were exiled under your opponents' control this turn</examplecapture>
[Dependent]
public class VrenTheRelentlessEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["create x 1/1 black rat creature tokens with \"this token gets +1/+1 for each other rat you control,\" where x is the number of creatures that were exiled under your opponents' control this turn"];

    // Each end step: X 1/1 black Rats with '+1/+1 for each other Rat you control', X = creatures exiled from opponents' control this turn.
    public Ir.IrNode Means => new Ir.CreateTokens(
        new Ir.TokenSpec(
            ["Creature"],
            ["Rat"],
            ["Black"],
            1,
            1,
            Abilities: [
                new Ir.StaticAbility(
                    new Ir.Pump(
                        ThisCard,
                        1,
                        1,
                        PerEach: new Ir.CountOf(
                            new Ir.ObjectSelector(Ir.Quantifier.All, new([CreatureType.Rat], [Ir.Distinction.Other], YouControl)))))]),
        new Ir.Special("CreaturesExiledFromOpponentsThisTurn"));
}
