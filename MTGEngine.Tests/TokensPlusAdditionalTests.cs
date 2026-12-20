using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>"Those tokens plus an additional food token are created instead" (Peregrin Took), "… plus an additional 1/1 colorless thopter artifact creature token with flying" (Stridehangar Automaton): one more token, once for the event.</summary>
public sealed class TokensPlusAdditionalTests
{
    static readonly PlayerId P0 = new(0);

    static Game With(string card)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, new PassiveAgent(), new PassiveAgent(), 7);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named(card), P0, P0, Zone.Hand)));
        game.MoveToZone(id, Zone.Battlefield, P0);
        return game;
    }

    static int Tokens(Game game, string subtype) => game.State.Battlefield.Count(x => x.IsToken && x.Card.Subtypes.Contains(subtype));

    [Fact]
    public void Peregrin_took_adds_a_food()
    {
        var game = With("Peregrin Took");
        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);

        Assert.Equal(1, Tokens(game, "Treasure"));
        Assert.Equal(1, Tokens(game, "Food"));
    }

    [Fact]
    public void Stridehangar_adds_a_thopter_only_for_artifact_tokens()
    {
        var game = With("Stridehangar Automaton");
        game.CreateToken(new TokenSpec(Types: ["Creature"], Subtypes: ["Bear"], Power: new Fixed(2), Toughness: new Fixed(2)), P0);
        Assert.Equal(0, Tokens(game, "Thopter"));

        game.CreateToken(new TokenSpec(Predefined: "Treasure"), P0);
        Assert.Equal(1, Tokens(game, "Thopter"));
    }
}
