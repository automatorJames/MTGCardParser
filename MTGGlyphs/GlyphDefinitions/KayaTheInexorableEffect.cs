namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Card-specific effect of Kaya the Inexorable, held as one literal for the game engine until the grammar models it.</summary>
/// <exampledoc>Kaya the Inexorable</exampledoc>
/// <examplecapture>you get an emblem with "at the beginning of your upkeep, you may cast a legendary spell from your hand, from your graveyard, or from among cards you own in exile without paying its mana cost</examplecapture>
[Dependent]
public class KayaTheInexorableEffect : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["you get an emblem with \"at the beginning of your upkeep, you may cast a legendary spell from your hand, from your graveyard, or from among cards you own in exile without paying its mana cost"];

    public Ir.IrNode Means => new Ir.CreateEmblem(
        You,
        new Ir.TriggeredAbility(
            new Ir.PhaseEvent(new("Upkeep", "Beginning", You)),
            new Ir.Optional(
                new Ir.PlayCard(
                    You,
                    new Ir.Union(
                        [
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Supertype.Legendary], Zone: new("Hand", You)),
                                1),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Supertype.Legendary], Zone: new("Graveyard", You)),
                                1),
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Count,
                                new([Ir.ObjectKind.Card], [Supertype.Legendary], new(You, "Own"), Zone: new("Exile")),
                                1)],
                        Ir.Connective.Or),
                    Free: true),
                You)));
}
