using System.Collections.Immutable;

namespace MTGEngine.Tests;

/// <summary>
/// "Can't be sacrificed" as a standing restriction (Hithlain Rope, Alexios, Garland, Assault Suit): it can't be chosen for a
/// sacrifice an effect asks for, nor paid as a cost. "Can't attack its owner" (Alexios) and "… or planeswalkers its owner
/// controls" (Xantcha): the attacking creature's owner, whoever controls it. "The player to your right gains control of this
/// artifact" (Hithlain Rope): the opponent.
/// </summary>
public sealed class StandingSacrificeAndOwnerTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Agent : IDecisionMaker
    {
        public ObjectId? Pick;
        public PlayerId? PickPlayer;
        public ObjectId? Spell;
        public readonly List<ChooseAttackers> Attacks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            switch (decision)
            {
                case ChooseAction act when Spell is { } spell:
                {
                    var i = act.Options.FindIndex(x => x is CastSpell c && c.Card == spell);
                    if (i < 0)
                        return DecisionResponse.Pass;
                    Spell = null;
                    return DecisionResponse.Choose(i);
                }
                case ChooseAction:
                    return DecisionResponse.Pass;
                case ChooseTargets targets:
                    return DecisionResponse.Of(targets.Candidates.Where(x => x.IsObject && x.Object == Pick || x.IsPlayer && x.Player == PickPlayer).Take(1)
                        .DefaultIfEmpty(targets.Candidates.FirstOrDefault()).Take(Math.Max(targets.Min, 1)));
                case ChooseAttackers attackers:
                    Attacks.Add(attackers);
                    // Every attack allowed, each creature at the first defender it may attack.
                    return new DecisionResponse(Attacks: (attackers.LegalAttacks ?? []).GroupBy(x => x.Attacker).Select(g => g.First()).ToImmutableList());
                case ChooseBlockers:
                    return new DecisionResponse(Blocks: []);
                case YesNo:
                    return new DecisionResponse(Yes: true);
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
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Swamp"), 30)), Cards.DeckOf("B", (Cards.Basic("Forest"), 30)), us, them, 0);
        game.Emit(new StepBegan(Step.Main1, P0));
        return (game, us, them);
    }

    static ObjectId Put(Game game, CardDefinition card, PlayerId owner, PlayerId? controller = null, Zone zone = Zone.Battlefield)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card, owner, controller ?? owner, Zone.Hand)));
        if (zone != Zone.Hand)
            game.MoveToZone(id, zone, controller ?? owner);
        game.Emit(new SummoningSicknessCleared(controller ?? owner));
        return id;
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

    static void Cast(Game game, ObjectId spell)
    {
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == spell), P0);
        Settle(game);
    }

    [Fact]
    public void A_creature_that_cant_be_sacrificed_isnt_chosen_for_an_edict()
    {
        var (game, us, _) = Start();
        for (var n = 0; n < 4; n++)
            Put(game, Cards.Basic("Swamp"), P0);
        var alexios = Put(game, Cards.Named("Alexios, Deimos of Kosmos"), P0);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P0);
        var first = Put(game, Cards.Named("Diabolic Edict"), P0, zone: Zone.Hand);
        var second = Put(game, Cards.Named("Diabolic Edict"), P0, zone: Zone.Hand);
        us.PickPlayer = P0;
        us.Pick = alexios;

        // Asked to sacrifice a creature, the player wanting to give up Alexios has to give up the bear.
        Cast(game, first);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
        Assert.Equal(Zone.Battlefield, game.State.Object(alexios).Zone);

        // With nothing else, nothing is sacrificed.
        Cast(game, second);
        Assert.Equal(Zone.Battlefield, game.State.Object(alexios).Zone);
    }

    [Fact]
    public void Xantcha_cant_attack_its_owner_from_the_other_side()
    {
        var (game, _, them) = Start();
        var xantcha = Put(game, Cards.Named("Xantcha, Sleeper Agent"), P0, P1);
        var bear = Put(game, Cards.Vanilla("Bear", "{1}{G}", 2, 2), P1);

        game.PlayTurn(P1);

        var offered = them.Attacks.SelectMany(x => x.LegalAttacks ?? []).Select(x => x.Attacker).ToList();
        Assert.Contains(bear, offered);
        Assert.DoesNotContain(xantcha, offered);
        Assert.Equal(18, game.State.Player(P0).Life);
    }

    [Fact]
    public void Alexios_attacks_whoever_isnt_its_owner()
    {
        var (game, us, them) = Start();
        var alexios = Put(game, Cards.Named("Alexios, Deimos of Kosmos"), P0);

        // On the other player's turn they take Alexios over, but it can't attack its owner.
        game.PlayTurn(P1);
        Assert.Equal(P1, game.State.Object(alexios).Controller);
        Assert.DoesNotContain(alexios, them.Attacks.SelectMany(x => x.LegalAttacks ?? []).Select(x => x.Attacker));
        Assert.Equal(20, game.State.Player(P0).Life);

        // Back on its owner's turn it attacks the other player.
        game.PlayTurn(P0);
        Assert.Equal(P0, game.State.Object(alexios).Controller);
        Assert.Contains(alexios, us.Attacks.SelectMany(x => x.LegalAttacks ?? []).Select(x => x.Attacker));
        Assert.True(game.State.Player(P1).Life < 20);
    }

    [Fact]
    public void Hithlain_Rope_cant_be_sacrificed_and_passes_to_the_opponent()
    {
        var (game, _, _) = Start();
        for (var n = 0; n < 3; n++)
            Put(game, Cards.Basic("Swamp"), P0);
        var rope = Put(game, Cards.Named("Hithlain Rope"), P0);
        var lobelia = Put(game, Cards.Named("Lobelia, Defender of Bag End"), P0);
        Settle(game);

        // Lobelia's "sacrifice an artifact" can't be paid with the rope.
        Assert.DoesNotContain(game.LegalActions(P0).OfType<ActivateAbility>(), x => x.Source == lobelia);

        var hand = game.State.Player(P0).Hand.Count;
        var draw = game.LegalActions(P0).OfType<ActivateAbility>().Where(x => x.Source == rope).OrderBy(x => x.Index).Last();
        game.Take(draw, P0);
        Settle(game);
        Assert.Equal(hand + 1, game.State.Player(P0).Hand.Count);
        Assert.Equal(P1, game.State.Object(rope).Controller);
    }
}
