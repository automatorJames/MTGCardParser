using System.Collections.Immutable;
using MTGDuel.Server.Views;
using MTGEngine.Agents;
using MTGEngine.Core;
using Xunit;
using Zone = MTGEngine.Core.Zone;

namespace MTGDuel.Tests;

/// <summary>
/// The user's report: Osseous Sticktwister's question quoted its whole ability, "a huge paragraph each time". A question on the screen is the
/// choice alone (<see cref="YesNoWording"/>).
/// </summary>
public sealed class YesNoWordingTests(Corpus corpus) : IClassFixture<Corpus>
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    [Theory]
    [InlineData("You may: At the beginning of your end step, you may draw a card. if you do, discard a card unless a permanent entered the battlefield face down under your control this turn", "Oblivious Bookworm",
        "Oblivious Bookworm: you may draw a card. If you do, discard a card unless a permanent entered the battlefield face down under your control this turn?")]
    [InlineData("You may: Eerie — whenever an enchantment you control enters and whenever you fully unlock a room, you may return this card from your graveyard to your hand", null, "You may return this card from your graveyard to your hand?")]
    [InlineData("You may: Whenever another creature you control with power 2 or less enters, you may discard a card. if you do, draw a card. do this only once each turn", "Irreverent Gremlin",
        "Irreverent Gremlin: you may discard a card. If you do, draw a card. Do this only once each turn?")]
    [InlineData("You may: {1}{g}: you may return another creature you control to its owner's hand. if you do, this creature gains indestructible until end of turn", "Temur Sabertooth",
        "Temur Sabertooth: you may return another creature you control to its owner's hand. If you do, this creature gains indestructible until end of turn?")]
    [InlineData("You may: As this land enters, you may pay 2 life. if you don't, it enters tapped", "Steam Vents", "Steam Vents: you may pay 2 life. If you don't, it enters tapped?")]
    [InlineData("You may: 1—9 | you may put that card on top of your library", null, "You may put that card on top of your library?")]
    [InlineData("You may: Iii — you may put an artifact card with mana value 5 or less from your hand onto the battlefield", null, "You may put an artifact card with mana value 5 or less from your hand onto the battlefield?")]
    [InlineData("You may: [−6]: you get an emblem with \"whenever a land you control enters, you may draw a card.\"", null, "You may draw a card?")]
    // What a trigger did before it offers the choice isn't left out, nor is a question that says it already changed.
    [InlineData("You may: Whenever this creature attacks, draw a card. you may discard a card", "Bear", "You may: Whenever this creature attacks, draw a card. you may discard a card")]
    [InlineData("You may draw a card?", "Bear", "You may draw a card?")]
    [InlineData("Pay {3}? If you don't, Bear is countered.", null, "Pay {3}? If you don't, Bear is countered.")]
    [InlineData("Pay {1} to prevent: whenever a player casts a creature spell, that player sacrifices a permanent of their choice unless they pay {1}?", null, "Pay {1}? If you don't: that player sacrifices a permanent of their choice.")]
    [InlineData("Pay {2} to prevent: {this} deals 3 damage to target creature unless its controller pays {2}?", null, "Pay {2}? If you don't: this deals 3 damage to target creature.")]
    // An activated ability's cost has been paid (Carrionette, Scarwood Bandits, Nicol Bolas, the Deceiver).
    [InlineData("Pay {2} to prevent: {2}{b}{b}: exile this card and target creature unless that creature's controller pays {2}. activate only if this card is in your graveyard?", null, "Pay {2}? If you don't: exile this card and target creature.")]
    [InlineData("Pay {2} to prevent: {2}{g}, {t}: unless an opponent pays {2}, gain control of target artifact for as long as this creature remains on the battlefield?", "Scarwood Bandits", "Pay {2}? If you don't: gain control of target artifact for as long as this creature remains on the battlefield (Scarwood Bandits).")]
    [InlineData("Discard a card to prevent: I, ii — each opponent sacrifices a creature of their choice unless they discard a card?", null, "Discard a card? If you don't: each opponent sacrifices a creature of their choice.")]
    [InlineData("Discard a card to prevent: draw three cards?", null, "Discard a card to prevent: draw three cards?")]
    public void A_question_is_the_choice_alone(string prompt, string name, string shown) => Assert.Equal(shown, YesNoWording.Short(prompt, name));

    sealed class Asked : IDecisionMaker
    {
        public readonly List<YesNo> Questions = [];
        readonly PassiveAgent _passive = new();

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            if (decision is YesNo yes && !yes.Prompt.StartsWith(Game.KeepPrompt, StringComparison.Ordinal))
                Questions.Add(yes);
            return _passive.Decide(state, decision);
        }
    }

    [Fact]
    public void Osseous_Sticktwister_asks_in_a_line()
    {
        string Question(params string[] hand)
        {
            var them = new Asked();
            var deck = new Deck("A", Enumerable.Repeat(corpus.Catalog.Definition("Swamp"), 40).ToImmutableList());
            var game = Game.Start([deck, deck], [new PassiveAgent(), them], 3);
            foreach (var card in game.State.Player(P1).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
            void Put(string name, PlayerId player, Zone zone)
            {
                var id = new ObjectId(game.State.NextObjectId);
                game.Emit(new ObjectCreated(new GameObject(id, corpus.Catalog.Definition(name), player, player, Zone.Hand)));
                if (zone != Zone.Hand)
                    game.MoveToZone(id, zone, player);
            }
            Put("Osseous Sticktwister", P0, Zone.Battlefield);
            Put("Grizzly Bears", P1, Zone.Battlefield);
            foreach (var type in new[] { "Swamp", "Baseball Bat", "Murder", "Midnight Mayhem" })
                Put(type, P0, Zone.Graveyard);
            foreach (var name in hand)
                Put(name, P1, Zone.Hand);
            game.PlayTurn(P0);
            return YesNoWording.Text(game.State, Assert.Single(them.Questions));
        }
        Assert.Equal("Sacrifice a nonland permanent or discard a card? If you don't, Osseous Sticktwister deals 2 damage to you.", Question("Murder"));
        // Only what they can do is offered.
        Assert.Equal("Sacrifice a nonland permanent? If you don't, Osseous Sticktwister deals 2 damage to you.", Question());
    }
}
