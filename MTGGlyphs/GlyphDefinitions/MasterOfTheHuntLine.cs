namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Master of the Hunt, held whole with what it means.</summary>
/// <exampledoc>Master of the Hunt</exampledoc>
[WholeLine]
public class MasterOfTheHuntLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{2}{g}{g}: create a 1/1 green wolf creature token named wolves of the hunt. it has \"bands with other creatures named wolves of the hunt.\" (any creatures named wolves of the hunt can attack in a band as long as at least one has \"bands with other creatures named wolves of the hunt.\" bands are blocked as a group. if at least two creatures named wolves of the hunt you control, one of which has \"bands with other creatures named wolves of the hunt,\" are blocking or being blocked by the same creature, you divide that creature's combat damage, not its controller, among any of the creatures it's being blocked by or is blocking"];

    public override Joiner Joiner => Joiner.None;

    // Wolves of the Hunt tokens that band together.
    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{2}", "{g}", "{g}"])],
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                ["Wolf"],
                ["Green"],
                1,
                1,
                "Wolves of the Hunt",
                [new("BandsWithOtherNamedWolvesOfTheHunt")]),
            1));
}
