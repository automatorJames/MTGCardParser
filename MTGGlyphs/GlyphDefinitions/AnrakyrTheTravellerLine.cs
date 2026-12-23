namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Anrakyr the Traveller, held whole with what it means.</summary>
/// <exampledoc>Anrakyr the Traveller</exampledoc>
[WholeLine]
public class AnrakyrTheTravellerLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["lord of the pyrrhian legions — whenever ", Nib.This, " attacks, you may cast an artifact spell from your hand or graveyard by paying life equal to its mana value rather than paying its mana cost"];

    public Ir.IrNode Means => new Ir.FlavorAbility(
        "Lord of the Pyrrhian Legions",
        new Ir.TriggeredAbility(
            new Ir.ObjectEvent(ThisCard, ["Attacks"]),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Count,
                        new([Ir.ObjectKind.Card], [CardType.Artifact], Zone: new("Hand/Graveyard", You)),
                        1),
                    ByPaying: new Ir.PayLife(new Ir.CharacteristicOf(new Ir.Reference(null, "it"), "ManaValue"))),
                You)));
}
