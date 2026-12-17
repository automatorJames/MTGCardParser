namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and fifty, from a Sonnet subagent playtest: a storm copy of Grapeshot ceased to exist once it
/// resolved and nothing of it was kept, so the duel log said "a card dealt 1 damage".
/// </summary>
public sealed class EngineRoundNineHundredFiftyTests
{
    static readonly PlayerId P0 = new(0);

    [Theory]
    // A copy of a spell, put into a graveyard as it resolved and gone from there: still known by what it was.
    [InlineData(true, true)]
    // A card that isn't a token never ceases, but nothing is invented for one either.
    [InlineData(false, false)]
    public void A_copy_gone_from_a_graveyard_is_still_known(bool token, bool known)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, Cards.Named("Lightning Bolt") with { IsToken = token }, P0, P0, Zone.Stack)));
        game.Emit(new ZoneMoved(id, Zone.Stack, Zone.Graveyard, P0));
        if (token)
            game.Emit(new ObjectCeased(id));
        Assert.Equal(known, game.State.Object(id) is null && game.State.LastKnownOf(id)?.Card.Name == "Lightning Bolt");
    }
}
