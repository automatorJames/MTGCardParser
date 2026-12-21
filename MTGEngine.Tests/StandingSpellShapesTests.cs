using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// One-off static and spell lines written as overrides from shapes the engine already runs: Song of the Dryads ("enchanted
/// permanent is a colorless forest land"), Confront the Assault ("cast this spell only if a creature is attacking you"),
/// Fated Clash (flash while a creature attacks and one blocks; two targets kept, the rest destroyed), Mists of Lórien (the
/// target and every other nonland permanent with its mana value bounced), Fell the Mighty (creatures with greater power than
/// the target's destroyed), Barroom Brawl (the opponent may copy it, the copy theirs) and Great Goblin ("armies you control
/// have trample").
/// </summary>
public sealed class StandingSpellShapesTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        /// <summary>Objects (and players) to pick for targets and choices, in order of preference.</summary>
        public readonly List<TargetRef> Prefer = [];
        public ObjectId? Spell;
        public Func<GameState, bool> When = _ => true;
        public Step? CastIn;
        public bool Yes;
        public bool Attack;
        public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> Blocks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when Spell is { } spell && When(state):
                {
                    var i = act.Options.FindIndex(x => x is CastSpell c && c.Card == spell);
                    if (i < 0)
                        return DecisionResponse.Pass;
                    Spell = null;
                    CastIn = state.Step;
                    return DecisionResponse.Choose(i);
                }
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                {
                    var take = Math.Max(targets.Min, Math.Min(1, targets.Max));
                    var preferred = Prefer.Where(targets.Candidates.Contains).Take(take).ToList();
                    return DecisionResponse.Of(preferred.Count >= take ? preferred : targets.Candidates.Take(take));
                }
                case ChooseAttackers attackers:
                    return new DecisionResponse(Attacks: Attack ? (attackers.LegalAttacks ?? []).GroupBy(x => x.Attacker).Select(g => g.First()).ToImmutableList() : []);
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: Blocks);
                case YesNo:
                    return new DecisionResponse(Yes: Yes);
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

    static void Lands(Game game, PlayerId player, string name, int count)
    {
        for (var n = 0; n < count; n++)
            Put(game, Cards.Basic(name), player);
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

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void Song_of_the_Dryads_makes_a_creature_a_colorless_forest()
    {
        var (game, us, _) = Start();
        Lands(game, P0, "Forest", 3);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var song = Put(game, Cards.Named("Song of the Dryads"), P0, Zone.Hand);
        us.Prefer.Add(TargetRef.Of(bear));
        Cast(game, song);

        var traits = Characteristics.Of(game.State, game.State.Object(bear));
        Assert.False(traits.IsCreature);
        Assert.Contains("Land", traits.Types);
        Assert.Contains("Forest", traits.Subtypes);
        Assert.Empty(traits.Colors);
    }

    [Fact]
    public void Confront_the_Assault_is_cast_only_while_a_creature_attacks_you()
    {
        var (game, us, them) = Start();
        Lands(game, P0, "Plains", 5);
        var confront = Put(game, Cards.Named("Confront the Assault"), P0, Zone.Hand);
        Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);

        // Nobody attacking: no.
        Assert.False(Castable(game, confront));

        // On the other player's turn, once their bear attacks.
        us.Spell = confront;
        them.Attack = true;
        game.PlayTurn(P1);
        Assert.Equal(Step.DeclareAttackers, us.CastIn);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P0 && x.IsToken && Characteristics.Of(game.State, x).IsCreature));
    }

    [Fact]
    public void Fated_Clash_has_flash_once_a_creature_attacks_and_one_blocks()
    {
        var (game, us, them) = Start();
        Lands(game, P0, "Plains", 5);
        var clash = Put(game, Cards.Named("Fated Clash"), P0, Zone.Hand);
        var keeper = Put(game, Cards.Vanilla("Wall", "{1}{W}", 0, 4), P0);
        var other = Put(game, Cards.Vanilla("Squire", "{1}{W}", 1, 2), P0);
        var attacker = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var bystander = Put(game, Cards.Vanilla("Elk", "{1}{G}", 3, 3), P1);
        game.Emit(new SummoningSicknessCleared(P1));

        // Cast as soon as it may be on the other player's turn: once blockers are declared, not before.
        us.Spell = clash;
        us.Blocks = [(keeper, attacker)];
        us.Prefer.AddRange([TargetRef.Of(keeper), TargetRef.Of(attacker)]);
        them.Attack = true;
        game.PlayTurn(P1);

        Assert.Equal(Step.DeclareBlockers, us.CastIn);
        Assert.Equal(Zone.Battlefield, game.State.Object(keeper).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(attacker).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(other).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(bystander).Zone);
    }

    [Fact]
    public void Scarring_Memories_has_flash_while_you_attack_with_a_legendary_creature()
    {
        var (game, us, _) = Start();
        Lands(game, P0, "Swamp", 4);
        var memories = Put(game, Cards.Named("Scarring Memories"), P0, Zone.Hand);
        Put(game, Cards.Named("Alexios, Deimos of Kosmos"), P0);

        // A sorcery: cast in the main phase as ever, or once Alexios is attacking.
        Assert.True(Castable(game, memories));
        game.Emit(new StepBegan(Step.BeginCombat, P0));
        Assert.False(Castable(game, memories));

        us.Spell = memories;
        us.When = state => state.Step != Step.Main1;
        us.Attack = true;
        game.PlayTurn(P0);
        Assert.Equal(Step.DeclareAttackers, us.CastIn);
        // 3 from the spell, 5 from Alexios with its upkeep counter.
        Assert.Equal(12, game.State.Player(P1).Life);
    }

    [Fact]
    public void Mists_of_Lorien_bounces_everything_nonland_with_the_targets_mana_value()
    {
        var (game, us, _) = Start();
        Lands(game, P0, "Island", 3);
        var mists = Put(game, Cards.Named("Mists of Lórien"), P0, Zone.Hand);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var squire = Put(game, Cards.Vanilla("Squire", "{1}{W}", 1, 2), P0);
        var elk = Put(game, Cards.Vanilla("Elk", "{2}{G}", 3, 3), P1);
        us.Prefer.Add(TargetRef.Of(bear));
        Cast(game, mists);

        Assert.Equal(Zone.Hand, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Hand, game.State.Object(squire).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(elk).Zone);
        Assert.Equal(3, game.State.Battlefield.Count(x => x.Controller == P0 && Characteristics.Of(game.State, x).Types.Contains("Land")));
    }

    [Fact]
    public void Fell_the_Mighty_destroys_creatures_more_powerful_than_the_target()
    {
        var (game, us, _) = Start();
        Lands(game, P0, "Plains", 5);
        var fell = Put(game, Cards.Named("Fell the Mighty"), P0, Zone.Hand);
        var squire = Put(game, Cards.Vanilla("Squire", "{1}{W}", 1, 2), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var elk = Put(game, Cards.Vanilla("Elk", "{2}{G}", 3, 3), P1);
        var giant = Put(game, Cards.Vanilla("Giant", "{4}{R}", 5, 5), P0);
        us.Prefer.Add(TargetRef.Of(bear));
        Cast(game, fell);

        Assert.Equal(Zone.Battlefield, game.State.Object(squire).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(elk).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(giant).Zone);
    }

    [Fact]
    public void Barroom_Brawls_copy_belongs_to_the_opponent()
    {
        var (game, us, them) = Start();
        Lands(game, P0, "Forest", 2);
        var brawl = Put(game, Cards.Named("Barroom Brawl"), P0, Zone.Hand);
        var mine = Put(game, Cards.Vanilla("Elk", "{2}{G}", 3, 3), P0);
        var first = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);
        var second = Put(game, Cards.Vanilla("Cub", "{1}{G}", 2, 2), P1);
        us.Prefer.AddRange([TargetRef.Of(mine), TargetRef.Of(first)]);
        // They copy it; their copy has their creature (the cub, the bear being dead) fight ours.
        them.Yes = true;
        them.Prefer.AddRange([TargetRef.Of(second), TargetRef.Of(mine)]);
        Cast(game, brawl);

        Assert.Equal(Zone.Graveyard, game.State.Object(first).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(second).Zone);
        Assert.Equal(Zone.Graveyard, game.State.Object(mine).Zone);
    }

    [Fact]
    public void Armies_you_control_have_trample()
    {
        var (game, _, _) = Start();
        Put(game, Cards.Named("Great Goblin, Foul-Hearted"), P0);
        var army = Put(game, Cards.Vanilla("Army", "{0}", 1, 1, "Army"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        Settle(game);

        Assert.True(Characteristics.Of(game.State, game.State.Object(army)).HasKeyword("Trample"));
        Assert.False(Characteristics.Of(game.State, game.State.Object(bear)).HasKeyword("Trample"));
    }
}
