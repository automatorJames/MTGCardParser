using System.Collections.Immutable;
using MTGRulesIR.Model;

namespace MTGEngine.Tests;

/// <summary>
/// Engine round nine hundred and thirty-one, from harness playtests: Reanimate couldn't target Spirit of the Night in a
/// graveyard (its protection from black worked there); Gempalm Incinerator's cycling damage was dealt by the creature it
/// targeted; Sawblade Skinripper's "that much damage" was none; a lone creature was offered as a blocker for a menace
/// attacker, then dropped; Shard Phoenix's graveyard ability was listed as "ChangeZone".
/// </summary>
public sealed class EngineRoundNineHundredThirtyOneTests
{
    static readonly PlayerId P0 = new(0);
    static readonly PlayerId P1 = new(1);

    sealed class Player : IDecisionMaker
    {
        public ObjectId? Target;
        public ImmutableList<ObjectId> Attack = [];
        public List<ChooseBlockers> Asked = [];

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets when Target is { } aim && targets.Candidates.Contains(TargetRef.Of(aim)) => DecisionResponse.Of([TargetRef.Of(aim)]),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(1, targets.Min))),
            ChooseAttackers attackers => DecisionResponse.Of(attackers.Candidates.Where(Attack.Contains)),
            ChooseBlockers blockers => Blocked(blockers),
            YesNo => new DecisionResponse(Yes: true),
            ChooseOne => new DecisionResponse(0),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };

        DecisionResponse Blocked(ChooseBlockers blockers)
        {
            Asked.Add(blockers);
            return new DecisionResponse(Blocks: blockers.LegalBlocks);
        }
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

    static CardDefinition Creature(string name, string cost, int power, int toughness, params string[] subtypes)
    {
        var mana = ManaCost.Parse(cost);
        return new(name, mana, [], ["Creature"], [.. subtypes], power, toughness, null, [], [], [.. mana.Colored.Keys]);
    }

    static Game Started(Player first = null, Player second = null)
    {
        var game = GameExtensions.Started(Cards.DeckOf("A", (Cards.Basic("Island"), 30)), Cards.DeckOf("B", (Cards.Basic("Island"), 30)), first ?? new Player(), second ?? new Player(), 0);
        foreach (var p in new[] { P0, P1 })
            foreach (var id in game.State.Player(p).Hand.ToList())
                game.MoveToZone(id, Zone.Library);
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

    [Fact]
    public void Reanimate_targets_a_creature_card_with_protection_from_black_in_a_graveyard()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        var spirit = Put(game, Cards.Named("Spirit of the Night"), P1, Zone.Graveyard);
        var reanimate = Put(game, Cards.Named("Reanimate"), P0, Zone.Hand);
        var cast = game.LegalActions(P0).OfType<CastSpell>().FirstOrDefault(x => x.Card == reanimate);
        Assert.NotNull(cast);
        game.Take(cast, P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(spirit).Zone);
        Assert.Equal(P0, game.State.Object(spirit).Controller);
    }

    [Fact]
    public void On_the_battlefield_protection_from_black_still_stops_a_black_spell()
    {
        var game = Started();
        Put(game, Cards.Basic("Swamp"), P0);
        Put(game, Cards.Named("Spirit of the Night"), P1);
        var disfigure = Put(game, Cards.Named("Disfigure"), P0, Zone.Hand);
        Assert.DoesNotContain(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == disfigure);
    }

    [Fact]
    public void Gempalm_incinerators_cycling_damage_is_dealt_by_the_incinerator()
    {
        var you = new Player();
        var game = Started(you);
        Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Cards.Basic("Mountain"), P0);
        Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), P0);
        Put(game, Creature("Goblin", "{R}", 1, 1, "Goblin"), P0);
        var bear = Put(game, Creature("Bear", "{1}{G}", 2, 2), P1);
        you.Target = bear;
        var incinerator = Put(game, Cards.Named("Gempalm Incinerator"), P0, Zone.Hand);
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == incinerator), P0);
        Settle(game);
        var dealt = game.State.ThisTurnEventList.OfType<DamageDealt>().Single(x => x.Target == TargetRef.Of(bear));
        Assert.Equal(incinerator, dealt.Source);
        Assert.Equal(2, dealt.Amount);
        Assert.Equal(Zone.Graveyard, game.State.Object(bear).Zone);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Sawblade_skinripper_deals_as_much_damage_as_permanents_were_sacrificed(int sacrificed)
    {
        var you = new Player { Target = null };
        var game = Started(you);
        var ripper = Put(game, Cards.Named("Sawblade Skinripper"), P0);
        foreach (var _ in Enumerable.Range(0, 2 * sacrificed))
            Put(game, Cards.Basic("Island"), P0);
        foreach (var _ in Enumerable.Range(0, sacrificed))
        {
            Put(game, Creature("Rat", "{B}", 1, 1, "Rat"), P0);
            game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == ripper), P0);
            Settle(game);
        }
        var victim = Put(game, Creature("Wall", "{2}", 0, 5), P1);
        you.Target = victim;
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Equal(sacrificed, game.State.Object(victim).Damage);
    }

    [Fact]
    public void Sawblade_skinripper_does_nothing_when_nothing_was_sacrificed()
    {
        var game = Started();
        Put(game, Cards.Named("Sawblade Skinripper"), P0);
        game.Emit(new StepBegan(Step.End, P0));
        Settle(game);
        Assert.Empty(game.State.ThisTurnEventList.OfType<DamageDealt>());
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void A_menace_attacker_is_offered_to_block_only_when_two_creatures_can(int defenders, bool offered)
    {
        var you = new Player();
        var them = new Player();
        var game = Started(you, them);
        var ripper = Put(game, Cards.Named("Sawblade Skinripper"), P0);
        you.Attack = [ripper];
        foreach (var _ in Enumerable.Range(0, defenders))
            Put(game, Creature("Bear", "{1}{G}", 2, 2), P1);
        game.PlayTurn(P0);
        Assert.Equal(offered, them.Asked.Any(x => x.LegalBlocks.Any(b => b.Attacker == ripper)));
    }

    [Fact]
    public void Shard_phoenix_graveyard_ability_is_listed_by_its_text()
    {
        var game = Started();
        foreach (var _ in Enumerable.Range(0, 3))
            Put(game, Cards.Basic("Mountain"), P0);
        var phoenix = Put(game, Cards.Named("Shard Phoenix"), P0, Zone.Graveyard);
        game.Emit(new StepBegan(Step.Upkeep, P0));
        var action = game.LegalActions(P0).OfType<ActivateAbility>().Single(x => x.Source == phoenix);
        Assert.StartsWith("{R}{R}{R}: Return this card from your graveyard to your hand", action.Text);
    }
}
