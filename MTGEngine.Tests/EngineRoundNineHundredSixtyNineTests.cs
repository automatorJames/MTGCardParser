using MTGEngine.Agents.Heuristics;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and sixty-nine, from Sonnet subagent playtests.
/// </summary>
public sealed class EngineRoundNineHundredSixtyNineTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId who, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, who, who, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, who);
        return id;
    }

    [Theory]
    [InlineData("Thrun, the Last Troll", true)]
    [InlineData("Grizzly Bears", false)]
    public void The_bots_dont_counter_what_cant_be_countered(string spell, bool restrained)
    {
        // Force of Will pitched Conflux to counter Thrun, the Last Troll.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var i = 0; i < 4; i++)
            Put(game, Cards.Basic("Forest"), P0);
        for (var i = 0; i < 2; i++)
            Put(game, Cards.Basic("Island"), P1);
        var cast = Put(game, Cards.Named(spell), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == cast), P0);
        var counter = Put(game, Cards.Named("Counterspell"), P1, Zone.Hand);
        var answer = game.LegalActions(P1).OfType<CastSpell>().FirstOrDefault(x => x.Card == counter);
        Assert.NotNull(answer);
        Assert.Equal(restrained, Restraint.CountersNothing(game.State, P1, answer));
    }

    [Theory]
    [InlineData(true, 6)]
    [InlineData(false, 3)]
    public void Permanents_entering_together_see_each_other_enter(bool together, int lost)
    {
        // Genesis Wave put five Allies onto the battlefield, two Kalastria Healers among them: each Healer triggered only
        // for itself and the Allies put after it.
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        var allies = new[] { "Kalastria Healer", "Hada Freeblade", "Kalastria Healer" }.Select(x => Put(game, Cards.Named(x), P0, Zone.Hand)).ToList();
        var life = game.State.Player(P1).Life;
        foreach (var ally in allies)
        {
            game.MoveToZone(ally, Zone.Battlefield, P0);
            if (!together)
            {
                game.CheckStateAndTriggers();
                game.ResolveStack();
            }
        }
        game.CheckStateAndTriggers();
        game.ResolveStack();
        // Apart, the first Healer sees all three, the second only itself: 3 + 1 + … (each Healer: itself and the later ones).
        Assert.Equal(together ? lost : 4, life - game.State.Player(P1).Life);
    }
}
