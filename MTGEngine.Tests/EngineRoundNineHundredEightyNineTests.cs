
namespace MTGEngine.Tests;

public sealed class EngineRoundNineHundredEightyNineTests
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

    [Fact]
    public void Spellstutter_Sprite_counters_a_spell_up_to_the_number_of_faeries()
    {
        static Zone WallEndsIn(int faeries)
        {
            var game = Start();
            for (var i = 0; i < faeries - 1; i++)
                Put(game, Cards.Vanilla("Faerie", "{U}", 1, 1, "Faerie"), P1, Zone.Battlefield);
            var wall = Put(game, Cards.Vanilla("Wall", "{1}{G}", 0, 4, "Wall"), P0, Zone.Hand);
            game.Emit(new ManaAdded(P0, Color.Green, 2));
            game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == wall), P0);
            var sprite = Put(game, Cards.Named("Spellstutter Sprite"), P1, Zone.Hand);
            game.Emit(new ManaAdded(P1, Color.Blue, 2));
            game.Take(Assert.Single(game.LegalActions(P1).OfType<CastSpell>(), a => a.Card == sprite), P1);
            game.ResolveStack();
            return game.State.Object(wall).Zone;
        }
        // The Sprite and another Faerie: two, so the mana value 2 Wall is countered.
        Assert.Equal(Zone.Graveyard, WallEndsIn(faeries: 2));
        // Negative case: the Sprite alone counts one, too few for the Wall.
        Assert.Equal(Zone.Battlefield, WallEndsIn(faeries: 1));
    }

    [Fact]
    public void Ensnaring_Bridge_stops_a_Batterskull_germ_bigger_than_its_controllers_hand()
    {
        static bool CanAttack(int handSize)
        {
            var game = Start();
            Put(game, Cards.Named("Ensnaring Bridge"), P0, Zone.Battlefield);
            var skull = Put(game, Cards.Named("Batterskull"), P0, Zone.Battlefield);
            game.CheckStateAndTriggers();
            game.ResolveStack();
            var germ = game.State.Battlefield.Single(x => x.Card.IsToken && x.Controller == P0).Id;
            game.Emit(new SummoningSicknessCleared(P0));
            for (var i = 0; i < handSize; i++)
                Put(game, Cards.Basic("Forest"), P0, Zone.Hand);
            return !Characteristics.Of(game.State, game.State.Object(germ)).Cant("Attack");
        }
        // The Germ is 4/4 with Batterskull: two cards in hand keeps it home.
        Assert.False(CanAttack(handSize: 2));
        // Negative case: with four cards in hand, its 4 power isn't greater, so it may attack.
        Assert.True(CanAttack(handSize: 4));
    }

    [Fact]
    public void The_bot_picks_an_X_its_own_Chalice_wont_counter()
    {
        static int Chosen(bool chalice)
        {
            var game = Start();
            if (chalice)
            {
                var cup = Put(game, Cards.Named("Chalice of the Void"), P0, Zone.Battlefield);
                game.Emit(new CountersChanged(cup, "charge", 3));
            }
            var cornucopia = Put(game, Cards.Named("Astral Cornucopia"), P0, Zone.Hand);
            return new MTGEngine.Agents.Heuristics.HeuristicAgent(1).Decide(game.State, new ChooseNumber(P0, "Choose X", 0, 1, cornucopia)).Number;
        }
        // X = 1 makes Astral Cornucopia mana value 3, which the Chalice on 3 counters: X = 0 instead.
        Assert.Equal(0, Chosen(chalice: true));
        // Negative case: with no Chalice, the largest X.
        Assert.Equal(1, Chosen(chalice: false));
    }

    [Fact]
    public void Mystical_Teachings_finds_one_card_an_instant_or_one_with_flash()
    {
        var game = Start(new Taking());
        var teachings = Put(game, Cards.Named("Mystical Teachings"), P0, Zone.Hand);
        var instant = Put(game, Cards.Named("Heartless Act"), P0, Zone.Library);
        var flash = Put(game, Cards.Named("Spellstutter Sprite"), P0, Zone.Library);
        game.Emit(new ManaAdded(P0, Color.Blue, 4));
        var before = game.State.Player(P0).Hand.Count;
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), a => a.Card == teachings), P0);
        game.ResolveStack();
        // "An instant card or a card with flash": one of them, not one of each.
        Assert.Equal(before, game.State.Player(P0).Hand.Count);
        Assert.Single(new[] { instant, flash }, x => game.State.Object(x).Zone == Zone.Hand);
    }

    sealed class Taking : IDecisionMaker
    {
        public DecisionResponse Decide(GameState state, Decision decision) => decision switch
        {
            ChooseTargets targets => DecisionResponse.Of(targets.Candidates.Take(Math.Max(targets.Min, targets.Max))),
            YesNo => new DecisionResponse(Yes: true),
            ChooseAction => DecisionResponse.Pass,
            _ => new DecisionResponse(),
        };
    }
}
