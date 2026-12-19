using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandSixteenTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    static Game Start(IDecisionMaker agent = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Forest"), 30));
        var game = GameExtensions.Started(deck, deck, agent ?? new PassiveAgent(), new PassiveAgent(), 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return game;
    }

    // Batch 1015: Ride Down destroyed Venerated Loxodon blocking Chief of the Edge, and the Chief dealt no damage: "creatures
    // that were blocked by that creature this combat" asked the destroyed blocker what it blocks, and it blocks nothing now.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ride_Down_gives_trample_to_what_its_target_blocked(bool blocked)
    {
        var game = Start();
        var chief = Put(game, Cards.Vanilla("Chief", "{W}{B}", 3, 2, "Warrior"), P0, Zone.Battlefield);
        var other = Put(game, Cards.Vanilla("Other", "{W}", 2, 2, "Warrior"), P0, Zone.Battlefield);
        var wall = Put(game, Cards.Vanilla("Loxodon", "{4}{W}", 4, 4, "Elephant"), P1, Zone.Battlefield);
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new StepBegan(Step.DeclareAttackers, P0));
        game.Emit(new AttackersDeclared(P0, [chief, other], ImmutableDictionary<ObjectId, TargetRef>.Empty.Add(chief, TargetRef.Of(P1)).Add(other, TargetRef.Of(P1))));
        game.Emit(new StepBegan(Step.DeclareBlockers, P0));
        game.Emit(new BlockersDeclared(P1, [(wall, blocked ? chief : other)]));
        var ride = Put(game, Cards.Named("Ride Down"), P0, Zone.Hand);
        var effect = game.State.Object(ride).Card.Abilities.OfType<SpellAbility>().Single().Effect;
        var slot = Assert.Single(TargetSlots.Of([effect]));
        Interpreter.Execute(effect, new EffectContext(game, P0, ride, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance) { [slot.Selector] = [TargetRef.Of(wall)] }));
        Assert.NotEqual(Zone.Battlefield, game.State.Object(wall).Zone);
        Assert.Equal(blocked, Characteristics.Of(game.State, game.State.Object(chief)).HasKeyword("Trample"));
        // Negative case: the creature it didn't block gets nothing.
        Assert.Equal(!blocked, Characteristics.Of(game.State, game.State.Object(other)).HasKeyword("Trample"));
        var life = game.State.Players[1].Life;
        Assert.True(game.State.Object(chief).Attacking);
        game.Emit(new StepBegan(Step.CombatDamage, P0));
        typeof(Game).GetMethod("CombatDamage", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.Invoke(game, [true, false]);
        // The one blocked tramples over for all its damage, its blocker gone, beside the one unblocked.
        Assert.Equal(life - 5, game.State.Players[1].Life);
    }

    // Batch 1015: a Forest enchanted by Old-Growth Troll ("enchanted forest has '{t}: add {g}{g}'"), a Swamp too under Urborg,
    // was tapped for {b}{b}: a permanent's mana abilities were one source, every color at the largest amount any one made.
    [Theory]
    [InlineData("{B}{B}", 1, 1)]
    [InlineData("{G}{G}", 2, 0)]
    public void A_land_makes_each_color_in_the_amount_its_ability_makes(string cost, int fromForest, int fromUrborg)
    {
        var game = Start();
        var forest = Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var urborg = Put(game, Cards.Named("Urborg, Tomb of Yawgmoth"), P0, Zone.Battlefield);
        var troll = Put(game, Cards.Named("Old-Growth Troll"), P0, Zone.Battlefield);
        game.Destroy(troll);
        for (var i = 0; i < 5; i++)
        {
            game.CheckStateAndTriggers();
            if (game.State.Stack.Count > 0)
                game.ResolveStack();
        }
        Assert.Equal(forest, game.State.Object(troll).AttachedTo);
        var plan = ManaPayment.Plan(game.State, P0, ManaCost.Parse(cost));
        Assert.NotNull(plan);
        Assert.Equal(fromForest, plan.Where(x => x.Source.Id == forest).Sum(x => x.Source.Total));
        // Negative case: {g}{g} is the Forest's alone, Urborg left untapped.
        Assert.Equal(fromUrborg, plan.Where(x => x.Source.Id == urborg).Sum(x => x.Source.Total));
        Assert.True(plan.Count(x => x.Source.Id == forest) <= 1);
    }
}
