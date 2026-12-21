using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// Wraths and counters written as overrides from shapes the engine already runs: Deadly Tempest ("each player loses life equal
/// to the number of creatures they controlled that were destroyed this way"), Ceaseless Conflict (a token for each nontoken
/// creature you controlled destroyed this way), Iridian Maelstrom ("each creature that isn't all colors"), Ultimate
/// Nullification ("exile all creatures and graveyards"), Consign to Memory ("counter target triggered ability or colorless
/// spell") and Rite of the Raging Storm ("creatures named lightning rager can't attack you").
/// </summary>
public sealed class StandingWrathShapesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public readonly List<TargetRef> Prefer = [];
        public bool Attack;
        public readonly List<ChooseAttackers> Attacks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                {
                    var take = Math.Max(targets.Min, Math.Min(1, targets.Max));
                    var preferred = Prefer.Where(targets.Candidates.Contains).Take(take).ToList();
                    return DecisionResponse.Of(preferred.Count >= take ? preferred : targets.Candidates.Take(take));
                }
                case ChooseAttackers attackers:
                    Attacks.Add(attackers);
                    return new DecisionResponse(Attacks: Attack ? (attackers.LegalAttacks ?? []).GroupBy(x => x.Attacker).Select(g => g.First()).ToImmutableList() : []);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: false);
                case ChooseNumber asked:
                    return new DecisionResponse(Number: asked.Min);
                case ChooseOne:
                    return DecisionResponse.Choose(0);
                default:
                    return new DecisionResponse();
            }
        }
    }

    static (Game Game, Agent Us, Agent Them) Start()
    {
        var us = new Agent();
        var them = new Agent();
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Plains"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, us, them);
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        game.Emit(new SummoningSicknessCleared(owner));
        return id;
    }

    static void Lands(Game game, string name, int count)
    {
        for (var n = 0; n < count; n++)
            Put(game, Cards.Basic(name), P0);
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

    static bool Castable(Game game, ObjectId spell) => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);

    static void Cast(Game game, ObjectId spell, bool settle = true)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        if (settle)
            Settle(game);
    }

    static ObjectId Bear(Game game, PlayerId owner) => Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), owner);

    [Fact]
    public void Deadly_Tempest_costs_each_player_a_life_per_creature_of_theirs_destroyed()
    {
        var (game, _, _) = Start();
        Lands(game, "Swamp", 6);
        var tempest = Put(game, Cards.Named("Deadly Tempest"), P0, Zone.Hand);
        Bear(game, P0);
        Bear(game, P0);
        Bear(game, P1);
        Bear(game, P1);
        Bear(game, P1);
        Cast(game, tempest);

        Assert.DoesNotContain(game.State.Battlefield, x => Characteristics.Of(game.State, x).IsCreature);
        Assert.Equal(18, game.State.Player(P0).Life);
        Assert.Equal(17, game.State.Player(P1).Life);
    }

    [Fact]
    public void Ceaseless_Conflict_makes_a_spirit_for_each_nontoken_creature_of_yours_destroyed()
    {
        var (game, _, _) = Start();
        Lands(game, "Plains", 5);
        var conflict = Put(game, Cards.Named("Ceaseless Conflict"), P0, Zone.Hand);
        Bear(game, P0);
        Bear(game, P0);
        Bear(game, P1);
        Cast(game, conflict);

        var spirits = game.State.Battlefield.Where(x => Characteristics.Of(game.State, x).IsCreature).ToList();
        Assert.Equal(2, spirits.Count);
        Assert.All(spirits, x => Assert.True(x.IsToken && x.Controller == P0));
    }

    [Fact]
    public void Iridian_Maelstrom_spares_only_creatures_of_all_colors()
    {
        var (game, _, _) = Start();
        foreach (var basic in new[] { "Plains", "Island", "Swamp", "Mountain", "Forest" })
            Lands(game, basic, 1);
        var maelstrom = Put(game, Cards.Named("Iridian Maelstrom"), P0, Zone.Hand);
        var rainbow = Put(game, Cards.Vanilla("Avatar", "{W}{U}{B}{R}{G}", 5, 5), P1);
        var gold = Put(game, Cards.Vanilla("Hybrid", "{W}{U}{B}{R}", 4, 4), P1);
        var bear = Bear(game, P0);
        Cast(game, maelstrom);

        Assert.Equal(Zone.Battlefield, game.State.Object(rainbow).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(gold).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Fact]
    public void Ultimate_Nullification_exiles_creatures_and_graveyards_and_goes_to_the_library_bottom()
    {
        var (game, us, _) = Start();
        Lands(game, "Plains", 6);
        var nullification = Put(game, Cards.Named("Ultimate Nullification"), P0, Zone.Hand);
        var isamaru = Put(game, Cards.Named("Isamaru, Hound of Konda"), P0);
        var bear = Bear(game, P1);
        var buried = Put(game, Cards.Named("Lightning Bolt"), P1, Zone.Graveyard);
        us.Prefer.Add(TargetRef.Of(isamaru));
        Cast(game, nullification);

        Assert.Equal(Zone.Exile, game.State.Object(isamaru).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Exile, game.State.Object(buried).Zone);
        Assert.Equal(nullification, game.State.Player(P0).Library[^1]);
    }

    [Fact]
    public void Consign_to_Memory_counters_a_triggered_ability_or_a_colorless_spell_only()
    {
        var (game, _, _) = Start();
        Lands(game, "Island", 3);
        var first = Put(game, Cards.Named("Consign to Memory"), P0, Zone.Hand);
        var second = Put(game, Cards.Named("Consign to Memory"), P0, Zone.Hand);
        var bolt = Put(game, Cards.Named("Lightning Bolt"), P0, Zone.Hand);
        var thopter = Put(game, Cards.Named("Ornithopter"), P0, Zone.Hand);
        Put(game, Cards.Basic("Mountain"), P0);

        // A red spell on the stack: nothing to counter.
        Cast(game, bolt, settle: false);
        Assert.False(Castable(game, first));
        Settle(game);

        // A colorless spell.
        Cast(game, thopter, settle: false);
        Cast(game, first);
        Assert.Equal(Zone.Graveyard, game.State.Object(thopter).Zone);

        // A triggered ability: Elvish Visionary's draw.
        var hand = game.State.Player(P0).Hand.Count;
        Put(game, Cards.Named("Elvish Visionary"), P0);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Cast(game, second);
        Assert.Equal(hand - 1, game.State.Player(P0).Hand.Count);
    }

    [Fact]
    public void Tales_End_counters_a_legendary_spell_too()
    {
        var (game, _, _) = Start();
        Lands(game, "Island", 2);
        Lands(game, "Plains", 1);
        var end = Put(game, Cards.Named("Tale's End"), P0, Zone.Hand);
        var isamaru = Put(game, Cards.Named("Isamaru, Hound of Konda"), P0, Zone.Hand);

        Cast(game, isamaru, settle: false);
        Cast(game, end);
        Assert.Equal(Zone.Graveyard, game.State.Object(isamaru).Zone);
    }

    [Fact]
    public void Lightning_ragers_cant_attack_the_rites_controller()
    {
        var (game, _, them) = Start();
        Put(game, Cards.Named("Rite of the Raging Storm"), P0);
        var bear = Bear(game, P1);
        them.Attack = true;

        game.PlayTurn(P1);

        var offered = them.Attacks.SelectMany(x => x.LegalAttacks ?? []).Select(x => x.Attacker).ToList();
        Assert.Contains(bear, offered);
        Assert.Single(offered.Distinct());
        Assert.Equal(18, game.State.Player(P0).Life);
    }
}
