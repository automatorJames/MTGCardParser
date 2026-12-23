namespace MTGGlyphs.GlyphDefinitions;

/// <summary>Rules text of Vazi, Keen Negotiator, held whole with what it means.</summary>
/// <exampledoc>Vazi, Keen Negotiator</exampledoc>
[Fallback]
public class VaziKeenNegotiatorRule : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["whenever an opponent casts a spell or activates an ability, if mana from a treasure was spent to cast it or activate it, put a +1/+1 counter on target creature, then draw a card"];

    public Ir.IrNode Means => new Ir.AbilityGroup(
        [
            new Ir.TriggeredAbility(
                new Ir.SpellCastEvent(
                    Player(Ir.PlayerKind.AnyOpponent),
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Spell], [new("ManaFromTreasure", Vocabulary: "SpellStatus")]))),
                Steps(
                    new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])), new("+1/+1", 1)),
                    new Ir.Draw(You, 1))),
            new Ir.TriggeredAbility(
                new Ir.PlayerAction(
                    Player(Ir.PlayerKind.AnyOpponent),
                    "Activate",
                    new Ir.ObjectSelector(
                        Ir.Quantifier.Any,
                        new([Ir.ObjectKind.Ability], [new("ManaFromTreasure", Vocabulary: "AbilityKindWord")]))),
                Steps(
                    new Ir.PutCounters(new Ir.ObjectSelector(Ir.Quantifier.Target, new([CardType.Creature])), new("+1/+1", 1)),
                    new Ir.Draw(You, 1)))]);
}
