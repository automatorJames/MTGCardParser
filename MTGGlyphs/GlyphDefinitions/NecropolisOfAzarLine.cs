namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Necropolis of Azar, held whole with what it means.</summary>
/// <exampledoc>Necropolis of Azar</exampledoc>
[WholeLine]
public class NecropolisOfAzarLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["{5}, remove a husk counter from ", Nib.This, ": put a spawn of azar token into play. treat this token as a black creature with a random power and toughness, each no less than 1 and no greater than 3, that has swampwalk"];

    public Ir.IrNode Means => new Ir.ActivatedAbility(
        [new Ir.PayMana(["{5}"]), new Ir.ActionCost(new Ir.RemoveCounters(ThisCard, new("husk", 1)))],
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Creature"],
                Colors: ["Black"],
                Power: new Ir.RandomNumber(1, 3),
                Toughness: new Ir.RandomNumber(1, 3),
                Name: "Spawn of Azar",
                Keywords: [new("Swampwalk")]),
            new Ir.Special("OneOrMore")));
}
