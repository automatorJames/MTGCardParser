using System.Collections.Immutable;

namespace MTGEngine.Tests;

public sealed class EngineRoundOneThousandFortyOneTests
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

    static Game Start(IDecisionMaker first = null)
    {
        var deck = Cards.DeckOf("A", (Cards.Basic("Mountain"), 30));
        var game = GameExtensions.Started(deck, deck, first ?? new PassiveAgent(), new PassiveAgent(), 0);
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

    /// <summary>Picks the most X offered, and the first of everything else.</summary>
    sealed class Greedy : IDecisionMaker
    {
        readonly PassiveAgent _rest = new();

        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseNumber { Prompt: "Choose X" } number => new DecisionResponse(Number: number.Max),
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(targets.Max)),
            YesNo => new DecisionResponse(Yes: true),
            _ => _rest.Decide(state, decision),
        };
    }

    // Batch 1041: Narset of the Ancient Way's −2 discarded Nicol Bolas, Dragon-God (mana value 5) and dealt 4, its own
    // mana value: "that card's mana value" is the discarded card's.
    [Theory]
    [InlineData("Narset of the Ancient Way")]
    [InlineData("Fiery Encore")]
    public void This_way_discard_damage_is_the_discarded_cards_mana_value(string card)
    {
        var game = Start(new Greedy());
        var wurm = Put(game, Cards.Named("Craw Wurm"), P0, Zone.Hand);
        Put(game, Cards.Named("Craw Wurm"), P0, Zone.Library);
        Put(game, Cards.Named("Craw Wurm"), P0, Zone.Library);
        var victim = Put(game, Cards.Named("Craw Wurm"), P1, Zone.Battlefield);
        for (var n = 0; n < 6; n++)
            Put(game, Cards.Basic("Mountain"), P0, Zone.Battlefield);
        for (var n = 0; n < 6; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        var source = Put(game, Cards.Named(card), P0, card.StartsWith("Narset") ? Zone.Battlefield : Zone.Hand);
        if (card.StartsWith("Narset"))
            game.Emit(new CountersChanged(source, "loyalty", 5));
        game.Emit(new PriorityGiven(P0));
        LegalAction act = card.StartsWith("Narset")
            ? game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == source && x.Text.Contains("discard", StringComparison.OrdinalIgnoreCase))
            : game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == source);
        game.Take(act, P0);
        Settle(game);

        Assert.Equal(Zone.Graveyard, game.State.Object(wurm).Zone);
        Assert.Equal(6, game.Log.OfType<DamageDealt>().Last(x => x.Target == TargetRef.Of(victim)).Amount);
    }

    // (Its "this way" is the −2's discard only, not Wild Mongrel's cost: pinned with the override.)
    [Fact]
    public void Narsets_this_way_trigger_ignores_other_discards()
    {
        var game = Start(new Greedy());
        var narset = Put(game, Cards.Named("Narset of the Ancient Way"), P0, Zone.Battlefield);
        game.Emit(new CountersChanged(narset, "loyalty", 5));
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Craw Wurm"), P0, Zone.Hand);
        Put(game, Cards.Named("Craw Wurm"), P1, Zone.Battlefield);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mongrel), P0);
        Settle(game);

        Assert.DoesNotContain(game.Log.OfType<Triggered>(), x => x.Item.Source == narset);
    }

    // Batch 1041 notes: Delighted Halfling's {T} mana ability and Emry, Lurker of the Loch's {T} ability were offered the turn
    // they entered, without haste.
    [Theory]
    [InlineData("Delighted Halfling")]
    [InlineData("Emry, Lurker of the Loch")]
    public void A_creature_that_just_entered_offers_no_tap_ability(string name)
    {
        var game = Start();
        Put(game, Cards.Named("Mox Amber"), P0, Zone.Graveyard);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        for (var n = 0; n < 5; n++)
            Put(game, Cards.Basic("Island"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Forest"), P0, Zone.Battlefield);
        var creature = Put(game, Cards.Named(name), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == creature), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, game.State.Object(creature).Zone);
        game.Emit(new PriorityGiven(P0));

        Assert.DoesNotContain(game.LegalActions(P0), x => x is ActivateAbility a && a.Source == creature || x is TapForMana t && t.Source == creature);
    }

    // Batch 1041: Kethis, the Hidden Hand's "exile two legendary cards from your graveyard: until end of turn, each legendary
    // card in your graveyard gains 'you may play this card from your graveyard'" resolved, and Mox Amber in the graveyard
    // wasn't offered.
    [Fact]
    public void Kethis_lets_legendary_cards_be_played_from_the_graveyard()
    {
        var game = Start(new Greedy());
        var kethis = Put(game, Cards.Named("Kethis, the Hidden Hand"), P0, Zone.Battlefield);
        for (var n = 0; n < 2; n++)
            Put(game, Cards.Named("Kinnan, Bonder Prodigy"), P0, Zone.Graveyard);
        var mox = Put(game, Cards.Named("Mox Amber"), P0, Zone.Graveyard);
        var isamaru = Put(game, Cards.Named("Isamaru, Hound of Konda"), P0, Zone.Graveyard);
        Put(game, Cards.Basic("Plains"), P0, Zone.Battlefield);
        game.Emit(new TurnBegan(2, P0));
        game.Emit(new StepBegan(Step.Main1, P0));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == kethis), P0);
        Settle(game);
        game.Emit(new PriorityGiven(P0));

        var legal = game.LegalActions(P0);
        var playable = new[] { mox, isamaru }.Where(id => game.State.Object(id).Zone == Zone.Graveyard).ToList();
        Assert.NotEmpty(playable);
        Assert.All(playable, id => Assert.Contains(legal, x => x is CastSpell c && c.Card == id));
    }

    // Batch 1041: Search's Pithing Needle named Mountain, the only card of theirs it had seen: its only ability is a mana
    // ability, which the Needle doesn't stop.
    [Fact]
    public void Pithing_needle_doesnt_name_a_card_with_only_mana_abilities()
    {
        var game = Start();
        var needle = Put(game, Cards.Named("Pithing Needle"), P0, Zone.Battlefield);
        Put(game, Cards.Basic("Mountain"), P1, Zone.Battlefield);
        Put(game, Cards.Named("Delighted Halfling"), P1, Zone.Battlefield);
        var options = Choices.Options("CardName", P0, EffectContext.Snapshot(game.State, P0, needle), null);
        var bot = new MTGEngine.Agents.Heuristics.HeuristicAgent(1);

        for (var seed = 0; seed < 5; seed++)
        {
            var named = new MTGEngine.Agents.Heuristics.HeuristicAgent(seed).Decide(game.State, new ChooseOne(P0, "Name a card", options) { NamingFor = needle, AnyName = "CardName" }).Index;
            Assert.False(options[named] is "Mountain" or "Delighted Halfling", options[named]);
        }
    }

    // Batch 1041: Search discarded three cards to Wild Mongrel outside combat, Circular Logic among them, its madness
    // trigger with no spell to counter.
    [Fact]
    public void Wild_mongrel_doesnt_discard_a_madness_counterspell_with_nothing_to_counter()
    {
        var game = Start();
        var mongrel = Put(game, Cards.Named("Wild Mongrel"), P0, Zone.Battlefield);
        Put(game, Cards.Named("Circular Logic"), P0, Zone.Hand);
        game.Emit(new PriorityGiven(P0));
        var pump = game.LegalActions(P0).OfType<ActivateAbility>().First(x => x.Source == mongrel);

        Assert.True(MTGEngine.Agents.Heuristics.Restraint.Pointless(game.State, P0, pump));
    }
}
