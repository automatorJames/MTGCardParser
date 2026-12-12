using MTGEngine.Agents;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round four hundred and ten (override batch 299): Winnowing - each player keeps the creature you choose of theirs and those of
/// theirs sharing a creature type with it, and sacrifices the rest.
/// </summary>
public sealed class EngineRoundFourHundredTenTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class EagerAgent(Func<YesNo, bool> yesNo = null, Func<ChooseNumber, int> pickNumber = null) : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision switch
            {
                ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Min > 0 ? targets.Min : targets.Max)),
                YesNo q when yesNo is not null => new DecisionResponse(Yes: yesNo(q)),
                YesNo => new DecisionResponse(Yes: true),
                ChooseNumber asked when pickNumber is not null => new DecisionResponse(Number: pickNumber(asked)),
                ChooseNumber asked => new DecisionResponse(Number: asked.Max),
                ChooseOne => new DecisionResponse(0),
                ChooseAction => DecisionResponse.Pass,
                _ => new DecisionResponse(),
            };
    }

    static ObjectId Put(Game game, CardDefinition card, int player, Zone zone = Zone.Battlefield, bool sick = false)
    {
        var id = new ObjectId(game.State.NextObjectId);
        var owner = new PlayerId(player);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone == Zone.Library)
            game.MoveToZone(id, zone, owner, position: 0);
        else if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        if (!sick)
            game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Forest"), 30)), Cards.DeckOf("B", (Cards.Basic("Plains"), 30)), first ?? new EagerAgent(), second ?? new EagerAgent(_ => false), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    static void Settle(Game game)
    {
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 0)
        {
            game.ResolveStack();
            game.CheckStateAndTriggers();
        }
    }

    static void Cast(Game game, ObjectId card)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(c => c.Card == card), P0);
        Settle(game);
    }

    static (int Power, int Toughness) Stats(Game game, ObjectId id)
    {
        var traits = Characteristics.Of(game.State, game.State.Object(id));
        return (traits.Power, traits.Toughness);
    }

    static List<GameObject> Tokens(Game game, PlayerId player, string subtype) =>
        game.State.Battlefield.Where(x => x.Controller == player && x.IsToken && x.Card.Subtypes.Contains(subtype)).ToList();

    [Fact]
    public void EachKeepsTheChosenAndItsKin()
    {
        var game = Started();
        for (var i = 0; i < 6; i++)
            Put(game, Cards.Basic("Plains"), 0);
        // The chooser takes the first candidate: the first of each player's put here.
        var warrior = Put(game, Creature("Elf Warrior", "{1}{G}", 2, 2, "Elf", "Warrior"), 0);
        var druid = Put(game, Creature("Elf Druid", "{G}", 1, 1, "Elf", "Druid"), 0);
        var goblin = Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), 0);
        var shaman = Put(game, Creature("Goblin Shaman", "{R}", 1, 1, "Goblin", "Shaman"), 1);
        var rogue = Put(game, Creature("Goblin Rogue", "{R}", 1, 1, "Goblin", "Rogue"), 1);
        var soldier = Put(game, Creature("Human Soldier", "{W}", 1, 1, "Human", "Soldier"), 1);
        var elf = Put(game, Creature("Elf Scout", "{G}", 1, 1, "Elf", "Scout"), 1);
        var winnowing = Put(game, Cards.Named("Winnowing"), 0, Zone.Hand);
        Settle(game);

        Cast(game, winnowing);

        foreach (var kept in new[] { warrior, druid, shaman, rogue })
            Assert.Equal(Zone.Battlefield, game.State.Object(kept).Zone);
        // Their elf shares a type with your chosen creature, not with theirs.
        foreach (var gone in new[] { goblin, soldier, elf })
            Assert.Equal(Zone.Graveyard, game.State.Object(gone).Zone);
    }
}
