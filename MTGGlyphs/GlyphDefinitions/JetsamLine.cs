namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Jetsam, held whole with what it means.</summary>
/// <exampledoc>Jetsam</exampledoc>
[WholeLine]
public class JetsamLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["each opponent mills three cards, then you may cast a spell from each opponent's graveyard without paying its mana cost. if a spell cast this way would be put into a graveyard, exile it instead"];

    // Mill three, then cast one of their cards free; it's exiled rather than put into a graveyard.
    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.SpellAbility(
                Steps(
                    new Ir.Mill(Player(Ir.PlayerKind.EachOpponent), 3),
                    new Ir.Optional(
                        new Ir.PlayCard(
                            You,
                            new Ir.ObjectSelector(
                                Ir.Quantifier.Any,
                                new(
                                    [Ir.ObjectKind.Card],
                                    [Not(CardType.Land)],
                                    Zone: new("Graveyard", Player(Ir.PlayerKind.AnyOpponent))),
                                1,
                                true),
                            Free: true),
                        You))),
            new Ir.ReplacementAbility(
                new Ir.Replacement(
                    new Ir.ObjectEvent(new Ir.Reference(null, "SpellCastThisWay"), ["IsPutIntoAGraveyard"]),
                    new Ir.Exile(new Ir.Reference(null, "it"))))]);
}
