using System.Collections.Immutable;
using MTGEngine.Agents.Heuristics;
using MTGEngine.Agents.Search;

namespace MTGEngine.Tests;

/// <summary>Report 20270101-002431: what acts only on attacking or blocking creatures isn't spent while there are none (<see cref="FightersOnly"/>).</summary>
public sealed class BotFightersOnlyTests
{
    static readonly PlayerId P0 = new(0), P1 = new(1);

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, owner);
        return id;
    }

    /// <summary>The eighth turn, the second player's, with empty hands.</summary>
    static Game Theirs(IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Swamp"), 40));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), second ?? new PassiveAgent(), 0);
        foreach (var player in new[] { P0, P1 })
            foreach (var card in game.State.Player(player).Hand.ToList())
                game.MoveToZone(card, Zone.Library);
        game.Emit(new TurnBegan(8, P1));
        game.Emit(new StepBegan(Step.BeginCombat, P1));
        return game;
    }

    static void Attack(Game game, params ObjectId[] attackers)
    {
        var who = game.State.Object(attackers[0]).Controller;
        if (game.State.ActivePlayer != who)
            game.Emit(new TurnBegan(9, who));
        game.Emit(new StepBegan(Step.DeclareAttackers, who));
        foreach (var attacker in attackers)
            game.Emit(new Tapped(attacker));
        game.Emit(new AttackersDeclared(who, [.. attackers], attackers.ToImmutableDictionary(x => x, _ => TargetRef.Of(who == P0 ? P1 : P0))));
    }

    [Theory]
    [InlineData("Sandstorm", true, false, true)]
    [InlineData("Hail Storm", true, false, true)]
    [InlineData("Choking Fumes", true, false, true)]
    [InlineData("Aetherize", true, false, true)]
    [InlineData("Aetherspouts", true, false, true)]
    [InlineData("Dispense Justice", true, false, true)]
    [InlineData("Settle the Wreckage", true, false, true)]
    // Only for fliers; and what helps waits for any of its own.
    [InlineData("Wind Shear", true, true, true)]
    [InlineData("Keep Watch", true, false, false)]
    [InlineData("Army of Allah", true, false, false)]
    // They do something else too, or act on more.
    [InlineData("Clinging Mists", false, false, false)]
    [InlineData("Holy Light", false, false, false)]
    public void What_acts_on_attackers_alone_waits_for_one_it_is_meant_for(string name, bool noneAttack, bool theyAttack, bool weAttack)
    {
        foreach (var (who, held) in new[] { ((PlayerId?)null, noneAttack), (P1, theyAttack), (P0, weAttack) })
        {
            var game = Theirs();
            var spell = Put(game, Cards.Named(name), P0, Zone.Hand);
            var (mine, foe) = (Put(game, Cards.Vanilla("Mine", "{1}{G}", 2, 2), P0), Put(game, Cards.Vanilla("Foe", "{1}{G}", 2, 2), P1));
            if (who is { } attacking)
                Attack(game, attacking == P0 ? mine : foe);
            Assert.Equal(held, FightersOnly.ForNothing(game.State, P0, new CastSpell(spell)));
        }
    }

    [Theory]
    [InlineData("Shipwreck Singer", "attacking creatures get -1/-1", "Grizzly Bears", false)]
    [InlineData("Leonin Bladetrap", "it deals 2 damage", "Grizzly Bears", false)]
    [InlineData("Leonin Bladetrap", "it deals 2 damage", "Wind Drake", true)]
    public void So_does_such_an_ability(string name, string text, string attacker, bool held)
    {
        var game = Theirs();
        var source = Put(game, Cards.Named(name), P0);
        game.Emit(new SummoningSicknessCleared(P0));
        foreach (var color in Colors.All)
            game.Emit(new ManaAdded(P0, color, 2));
        var foe = Put(game, Cards.Named(attacker), P1);
        ActivateAbility Use() => game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains(text, StringComparison.OrdinalIgnoreCase));
        Assert.True(FightersOnly.ForNothing(game.State, P0, Use()));
        Attack(game, foe);
        Assert.Equal(held, FightersOnly.ForNothing(game.State, P0, Use()));
    }

    /// <summary>The table of the report: two Nafs Asps against Hasran Ogress and Stone-Throwing Devils, a Forest and a Swamp, and Sandstorm in hand.</summary>
    static (Game Game, ObjectId[] Devils) Reported(int devils, IDecisionMaker first = null, IDecisionMaker second = null)
    {
        var game = Theirs(first, second);
        foreach (var card in new[] { "Hasran Ogress", "Sandstorm", "Junún Efreet", "Desert Twister", "Ebony Horse" })
            Put(game, Cards.Named(card), P0, Zone.Hand);
        foreach (var card in new[] { Cards.Basic("Swamp"), Cards.Basic("Forest"), Cards.Named("Nafs Asp"), Cards.Named("Nafs Asp") })
            Put(game, card, P0);
        foreach (var card in new[] { Cards.Basic("Swamp"), Cards.Basic("Swamp"), Cards.Basic("Swamp"), Cards.Named("Hasran Ogress") })
            Put(game, card, P1);
        ObjectId[] throwing = [.. Enumerable.Range(0, devils).Select(_ => Put(game, Cards.Named("Stone-Throwing Devils"), P1))];
        game.Emit(new SummoningSicknessCleared(P0));
        game.Emit(new SummoningSicknessCleared(P1));
        return (game, throwing);
    }

    static SearchAgent Bot(int seed) =>
        new(new HeuristicAgent(seed, restrain: true), new SearchOptions(Rollouts: 32, Horizon: 1, Seed: seed, Parallelism: 2, RolloutPolicy: s => new HeuristicAgent(s), HoldTricks: true, HoldInstants: true));

    [Fact]
    public void Sandstorm_is_weighed_only_once_attackers_are_declared()
    {
        var (game, devils) = Reported(1);
        List<string> Weighed()
        {
            game.Emit(new PriorityGiven(P0));
            var options = game.LegalActions(P0);
            Assert.Contains(options, x => x is CastSpell);
            return [.. Bot(1).Candidates(game.State, options).Select(i => new Plan(i).Describe(game.State, options))];
        }
        Assert.Equal(["pass"], Weighed());
        Attack(game, devils);
        Assert.Equal(["pass", "cast Sandstorm"], Weighed());
    }

    /// <summary>Attacks with everything or with nothing, and does nothing else.</summary>
    sealed class Attacker(bool attacks) : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) =>
            decision is ChooseAttackers { Candidates: var all } ? DecisionResponse.Of(attacks ? all : []) : _rest.Decide(state, decision);
    }

    [Theory]
    [InlineData(1, true), InlineData(2, true), InlineData(3, true), InlineData(1, false), InlineData(2, false)]
    public void In_their_turn_it_is_cast_once_three_creatures_it_kills_attack_and_not_otherwise(int seed, bool attacks)
    {
        var (game, devils) = Reported(3, Bot(seed), new Attacker(attacks));
        game.PlayTurn(P1);
        var log = game.Log.ToList();
        var cast = log.FindIndex(x => x is SpellCast);
        Assert.Equal(attacks, cast >= 0);
        if (!attacks)
            return;
        Assert.InRange(log.FindIndex(x => x is AttackersDeclared { Attackers.Count: > 0 }), 0, cast);
        Assert.All(devils, x => Assert.Equal(Zone.Graveyard, game.State.Object(x).Zone));
    }
}
