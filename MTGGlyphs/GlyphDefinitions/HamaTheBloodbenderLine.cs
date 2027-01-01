namespace MTGGlyphs.GlyphDefinitions;

/// <summary>A line of Hama, the Bloodbender, held whole with what it means.</summary>
/// <exampledoc>Hama, the Bloodbender</exampledoc>
[WholeLine]
public class HamaTheBloodbenderLine : Glyph, ICardSpecific
{
    public override Nib[] Nibs => ["when hama enters, target opponent mills three cards. exile up to one noncreature, nonland card from that player's graveyard. for as long as you control hama, you may cast the exiled card during your turn by waterbending {x} rather than paying its mana cost, where x is its mana value. (while paying a waterbend cost, you can tap your artifacts and creatures to help. each one pays for {1}"];

    // Mill three, exile a noncreature nonland card of theirs; cast it on your turns for {X} while you control Hama.
    public Ir.IrNode Means => new Ir.TriggeredAbility(
        new Ir.ObjectEvent(ThisCard, ["EntersTheBattlefield"]),
        Steps(
            new Ir.Mill(new Ir.PlayerSelector(Ir.PlayerKind.TargetOpponent, Binding: "#2"), 3),
            new Ir.Exile(
                new Ir.ObjectSelector(
                    Ir.Quantifier.Count,
                    new(
                        [Ir.ObjectKind.Card],
                        [Not(CardType.Creature), Not(CardType.Land)],
                        Zone: new("Graveyard", Player(Ir.PlayerKind.ThatPlayer))),
                    1,
                    true,
                    Binding: "#5")),
            new Ir.LetVariable(
                new Ir.PlayCard(
                    You,
                    new Ir.Reference("#5", "the exiled card"),
                    ByPaying: new Ir.KeywordCost(new("Waterbend", Cost: new Ir.PayMana(["{x}"]))),
                    Duration: new Ir.While(new Ir.Controls(You, ThisCard)),
                    If: new Ir.ItsPhase(new("Turn", Whose: You))),
                "X",
                new Ir.CharacteristicOf(new Ir.Reference("#5", "the exiled card"), "ManaValue"))));
}
