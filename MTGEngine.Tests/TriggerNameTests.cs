using MTGEngine.Agents;

namespace MTGEngine.Tests;

/// <summary>What a player ordering triggers of one card is told each is: the ability's own words, never its number on the card.</summary>
public sealed class TriggerNameTests
{
    static List<TriggeredAbility> Triggers(CardDefinition card) =>
        card.Abilities.Select(x => x is LabeledAbility { Ability: var inner } ? inner : x).OfType<TriggeredAbility>().Where(x => x.Effect is not null).ToList();

    static readonly Lazy<Game> _game = new(() =>
        GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), new PassiveAgent(), new PassiveAgent(), 0));

    /// <summary>All the card's triggers, as if they had triggered together.</summary>
    static List<string> Offered(CardDefinition card)
    {
        var me = new PlayerId(0);
        var source = new GameObject(new ObjectId(9999), card, me, me, Zone.Battlefield);
        var pending = Triggers(card).Select((x, i) => new PendingTrigger(source, x, null, me, AbilityIndex: i)).ToList();
        return pending.Select(x => _game.Value.DescribeTrigger(x, pending)).ToList();
    }

    [Theory]
    [InlineData("Overlord of the Floodpits", "Impending", "Whenever this permanent enters or attacks")]
    [InlineData("Citadel Siege", "At the beginning of combat on your turn", "At the beginning of combat on each opponent's turn")]
    [InlineData("Case of the Gorgon's Kiss", "When this case enters", "To solve — Three or more creature cards were put into graveyards from anywhere this turn")]
    [InlineData("Entropic Battlecruiser", "Whenever an opponent discards a card", "Whenever this spacecraft attacks")]
    [InlineData("Martha Jones", "When Martha Jones enters", "Whenever you sacrifice a clue")]
    [InlineData("Mardu Siegebreaker", "When this creature enters", "Whenever this creature attacks")]
    [InlineData("Merry, Warden of Isengard", "Partner with pippin", "Whenever one or more artifacts you control enter")]
    public void Each_is_named_by_its_words(string card, params string[] words) =>
        Assert.Equal(words.Select(x => $"{card} ({x})"), Offered(Cards.Named(card)));

    [Fact]
    public void No_card_offers_a_number_or_nothing_for_its_trigger() =>
        Assert.DoesNotContain(Cards.All.Where(x => Triggers(x).Count > 1).SelectMany(Offered), x => x.Contains("(ability ") || x.Contains("another of its") || x.Contains("{THIS}"));
}
