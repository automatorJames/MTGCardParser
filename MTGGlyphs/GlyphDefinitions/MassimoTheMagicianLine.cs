namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Massimo, the Magician, held whole with what it means.</summary>
/// <exampledoc>Massimo, the Magician</exampledoc>
[WholeLine]
public class MassimoTheMagicianLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever massimo or another creature you control enters, exile up to one target instant or sorcery card with mana value 1 from your graveyard. if a card is exiled this way, that creature gains \"whenever this creature deals combat damage to a player, copy the exiled card. you may cast the copy without paying its mana cost"];

    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(
            new Ir.Union(
                [
                    ThisCard,
                    new Ir.ObjectSelector(Ir.Quantifier.Any, new([CardType.Creature], Controller: YouControl), Other: true)],
                Ir.Connective.Or),
            ["EntersTheBattlefield"]),
        Steps(
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Target,
                    new(
                        [Ir.ObjectKind.Card],
                        With: [
                            new Ir.QualifierChoice([CardType.Instant, CardType.Sorcery]),
                            new Ir.CharacteristicBound(["ManaValue"], 1, Ir.Comparison.Equal)],
                        Zone: new("Graveyard", You)),
                    1,
                    true,
                    Binding: "#2")),
            new Ir.Conditional(
                new Ir.OutcomeCondition(You, "Did"),
                new Ir.GrantAbility(
                    new Ir.Reference(null, "that creature"),
                    new Ir.TriggeredAbility(
                        new Ir.ObjectEvent(ThisCard, ["DealsCombatDamageToAPlayer"]),
                        Steps(
                            new Ir.CopySpell(new Ir.Reference("#2", "the exiled card")),
                            new Ir.Optional(
                                new Ir.PlayCard(
                                    You,
                                    new Ir.ObjectSelector(Ir.Quantifier.Those, new([Ir.ObjectKind.Copy])),
                                    Free: true),
                                You)))))));
}
