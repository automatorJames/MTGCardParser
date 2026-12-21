using System.Collections.Immutable;
using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Conditions on what happened: "this spell costs {2} less to cast if a player attacked you during their last turn" (Avenge),
/// "activate only if you created a token this turn" (Idol of Oblivion) and "as long as two or more creatures died under your
/// control this turn" (Gimli, Mournful Avenger).
/// </summary>
public sealed class StaticHistoryConditionTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static Game Started()
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Swamp"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void Avenge_is_cheaper_if_a_player_attacked_you_during_their_last_turn(bool attacked, bool atYourPlaneswalkerOnly, bool castable)
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 4))
            Put(game, Cards.Basic("Plains"), P0);
        var avenge = Put(game, Cards.Named("Avenge"), P0, Zone.Hand);
        var raider = Put(game, Cards.Named("Grizzly Bears"), P1);
        var walker = Put(game, Cards.Named("Grizzly Bears"), P0);
        game.Emit(new TurnBegan(1, P1));
        if (attacked)
            game.Emit(new AttackersDeclared(P1, [raider], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(raider, atYourPlaneswalkerOnly ? TargetRef.Of(walker) : TargetRef.Of(P0))));
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));

        // {4}{W}{W} less {2}: four Plains.
        Assert.Equal(castable, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == avenge));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Idol_of_oblivion_draws_only_after_you_created_a_token(bool created)
    {
        var game = Started();
        var idol = Put(game, Cards.Named("Idol of Oblivion"), P0);
        if (created)
            game.CreateToken(new TokenSpec(Predefined: "Food"), P0);

        Assert.Equal(created, game.LegalActions(P0).OfType<ActivateAbility>().Any(x => x.Source == idol));
    }

    [Theory]
    [InlineData(0, 2, true)]
    [InlineData(0, 1, false)]
    [InlineData(1, 2, false)]
    public void Gimli_is_indestructible_after_two_of_your_creatures_died(int whose, int deaths, bool indestructible)
    {
        var game = Started();
        var gimli = Put(game, Cards.Named("Gimli, Mournful Avenger"), P0);
        var owner = new PlayerId(whose);
        foreach (var _ in Enumerable.Range(0, deaths))
            game.MoveToZone(Put(game, Cards.Named("Grizzly Bears"), owner), Zone.Graveyard, owner);

        Assert.Equal(indestructible, Characteristics.Of(game.State, game.State.Object(gimli)).HasKeyword("Indestructible"));
    }
}
