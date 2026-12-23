namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Overlord of the Hauntwoods, held whole with what it means.</summary>
/// <exampledoc>Overlord of the Hauntwoods</exampledoc>
[WholeLine]
public class OverlordOfTheHauntwoodsLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever this permanent enters or attacks, create a tapped colorless land token named everywhere that is every basic land type"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.EitherEvent([new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]), new Ir.ObjectEvent(ThisCard, ["Attacks"])]),
        new Ir.CreateTokens(
            new Ir.TokenSpec(
                ["Land"],
                ["Plains", "Island", "Swamp", "Mountain", "Forest"],
                ["Colorless"],
                Name: "Everywhere",
                Tapped: true),
            1));
}
