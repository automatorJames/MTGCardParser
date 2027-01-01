using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 131: cards with a longer ability no other card has, mostly activated, copying as they enter, or under an ability word.</summary>
public sealed class Parcel131Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What to do with priority, each as soon as it can be done, in this order; otherwise it is passed.</summary>
        public readonly Queue<Func<GameState, LegalAction, bool>> Acts = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAction act && Acts.Count > 0 && act.Options.FindIndex(x => Acts.Peek()(state, x)) is >= 0 and var at)
            {
                Acts.Dequeue();
                return DecisionResponse.Choose(at);
            }
            foreach (var (part, pick) in Picks)
                if (decision.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase))
                    switch (decision)
                    {
                        case ChooseTargets targets:
                            var names = pick.Split('|').ToList();
                            return DecisionResponse.Of(targets.Candidates.Where(x => names.Contains(Name(state, x))).OrderBy(x => names.IndexOf(Name(state, x))).Take(targets.Max));
                        case YesNo: return new DecisionResponse(Yes: pick != "no");
                        case ChooseNumber: return new DecisionResponse(Number: int.Parse(pick));
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            return rest.Decide(state, decision);
        }
    }

    static string Name(GameState state, TargetRef x) => x.IsPlayer ? "P" + x.Player.Value.Value : x.IsObject ? state.Object(x.Object.Value)?.Card.Name : null;

    static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Game, Mind[]> _minds = [];

    static Game Start(Do first = null, Do second = null)
    {
        Mind[] minds = [new(first ?? new Do()), new(second ?? new Do())];
        var game = CardPlay.Start(minds[0], minds[1]);
        _agents.AddOrUpdate(game, [minds[0].Rest, minds[1].Rest]);
        _minds.Add(game, minds);
        return game;
    }

    static Mind Of(Game game, PlayerId? who = null) => _minds.GetValue(game, _ => null)[(who ?? P0).Value];

    /// <summary>From now on this is the answer to prompts with that part.</summary>
    static void Say(Game game, string part, string pick, PlayerId? who = null) => Of(game, who).Picks[part] = pick;

    /// <summary>The names offered by the last choice of objects or players whose prompt has this part.</summary>
    static string Offer(Game game, string part = "", PlayerId? who = null) =>
        Of(game, who).Asked.OfType<ChooseTargets>().LastOrDefault(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase)) is { } asked ? string.Join(",", asked.Candidates.Select(x => Name(game.State, x)).Order()) : null;

    static int Times(Game game, string part, PlayerId? who = null) => Of(game, who).Asked.Count(x => x.Prompt.Contains(part, StringComparison.OrdinalIgnoreCase));

    static CardDefinition Body(string name, int power = 2, int toughness = 2, string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Creature(name, power, toughness, type, cost) with { Subtypes = [.. type.Split(' ')], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] };

    static ObjectId Mine(Game game, int power = 2, int toughness = 2, string name = "Mine", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P0);

    static ObjectId Foe(Game game, int power = 2, int toughness = 2, string name = "Foe", string type = "Bear", string cost = "{1}{G}", string keywords = "") =>
        Put(game, Body(name, power, toughness, type, cost, keywords), P1);

    static ObjectId Stone(Game game, PlayerId? owner = null, string name = "Stone") => Put(game, Thing(name, "{2}", "Artifact"), owner ?? P0);

    static ObjectId Charm(Game game, PlayerId? owner = null, string name = "Charm", string cost = "{1}{W}") => Put(game, Thing(name, cost, "Enchantment"), owner ?? P0);

    static CardDefinition Trick(string cost = "{1}", string type = "Sorcery", string name = "Trick") => Thing(name, cost, type);

    static ObjectId Held(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Hand);

    static ObjectId Held(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Hand);

    static ObjectId Grave(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Graveyard);

    static ObjectId Grave(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Graveyard);

    /// <summary>Puts cards that do nothing on top of a library, the first one topmost: "Ox:3" is a creature of mana value 3, "Rune:1:Instant" a card of that type, and a basic land is itself.</summary>
    static ObjectId[] Deck(Game game, string cards, PlayerId? of = null)
    {
        var ids = cards.Split(' ').Reverse().Select(x => x.Split(':')).Select(x => Top(game, x.Length == 1 ? Named(x[0]) : x.Length == 2 ? Creature(x[0], cost: $"{{{x[1]}}}") : Thing(x[0], $"{{{x[1]}}}", x[2].Split('+')), of)).ToArray();
        return [.. ids.Reverse()];
    }

    static string Bottoms(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.TakeLast(count).Select(x => game.State.Object(x).Card.Name).Order());

    static string HandOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Hand.Select(x => game.State.Object(x).Card.Name).Order());

    static string GraveOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Graveyard.Select(x => game.State.Object(x).Card.Name).Order());

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static void Go(Game game, Step step) => Combat(game, step, []);

    /// <summary>Ends the turn and plays these steps of the next one, which is <paramref name="player"/>'s, as the engine does.</summary>
    static void Turn(Game game, PlayerId player, params Step[] steps)
    {
        game.Emit(new CombatEnded());
        typeof(Game).GetMethod("Cleanup", Hidden).Invoke(game, null);
        game.Emit(new TurnBegan(game.State.Turn + 1, player));
        if (!steps.Contains(Step.Untap)) game.Emit(new SummoningSicknessCleared(player));
        foreach (var step in steps) Go(game, step);
        if (steps.Length == 0) game.Emit(new StepBegan(Step.Main1, player));
    }

    /// <summary>These attack, and what triggers has resolved. Names all that attack.</summary>
    static string Declare(Game game, params ObjectId[] attackers)
    {
        Combat(game, Step.BeginCombat, attackers);
        Combat(game, Step.DeclareAttackers, attackers);
        return string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name));
    }

    /// <summary>After <see cref="Declare"/>: these are the blocks wanted. Names all that block.</summary>
    static string Blocks(Game game, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        Combat(game, Step.DeclareBlockers, [], blocks);
        return string.Join(",", game.State.Battlefield.Where(x => x.Blocking is not null).Select(x => x.Card.Name));
    }

    static void Strike(Game game)
    {
        Go(game, Step.CombatDamage);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
    }

    static bool For(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<CastSpell>().Any(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way));
    }

    /// <summary>Casts the card from where it is for this mana, in the way named ("with mutate").</summary>
    static ObjectId As(Game game, ObjectId card, string mana, string way = null, PlayerId? by = null, bool settle = true, int left = 0)
    {
        Assert.True(For(game, card, mana, way, by), "not offered");
        game.Take(game.LegalActions(by ?? P0).OfType<CastSpell>().First(x => x.Card == card && (way is null || Game.AlternativeName(x.Alternative) == way)), by ?? P0);
        Assert.Equal(left, game.State.Player(by ?? P0).Pool.Total);
        if (settle) Settle(game);
        return card;
    }

    static ObjectId As(Game game, string card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    static ObjectId As(Game game, CardDefinition card, string mana, string way = null, PlayerId? by = null, bool settle = true) => As(game, Held(game, card, by), mana, way, by, settle);

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static void Draws(Game game, int count, PlayerId? who = null)
    {
        game.Draw(who ?? P0, count);
        Settle(game);
    }

    /// <summary>Taps it without anything else, for a play about untapping.</summary>
    static void Tire(Game game, params ObjectId[] ids)
    {
        foreach (var id in ids) game.Emit(new Tapped(id));
    }

    /// <summary>Casts the back face of a card from the hand for exactly this mana.</summary>
    static ObjectId Back(Game game, string card, string mana)
    {
        var id = Held(game, card);
        bool Open() => game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == id && x.Alternative == Game.BackFaceCast);
        foreach (var less in TooLittle(mana))
        {
            Pool(game, less);
            game.Emit(new PriorityGiven(P0));
            Assert.False(Open(), $"castable for {less}");
        }
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == id && x.Alternative == Game.BackFaceCast), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        return id;
    }

    static CardDefinition Golem(string name = "Golem", int power = 2, int toughness = 2, string cost = "{2}") => Body(name, power, toughness, "Golem", cost) with { Types = ["Artifact", "Creature"] };

    /// <summary>Taps or uses it for mana with an empty pool: the symbols it made.</summary>
    static string Makes(Game game, ObjectId source)
    {
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).First(x => x is TapForMana tap && tap.Source == source || x is ActivateAbility use && use.Source == source), P0);
        game.TapsForManaByHand = [];
        var pool = game.P0().Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>A step of combat in which the two players would declare different blocks.</summary>
    static void Blocking(Game game, (ObjectId, ObjectId)[] mine, (ObjectId, ObjectId)[] theirs)
    {
        (Of(game, P0).Rest.Blocking, Of(game, P1).Rest.Blocking) = (mine, theirs);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareBlockers]);
        Settle(game);
    }

    /// <summary>The library is these cards alone.</summary>
    static ObjectId[] Only(Game game, string cards, PlayerId? of = null)
    {
        game.Emit(new LibraryShuffled(of ?? P0, []));
        return Deck(game, cards, of);
    }

    static string Attacking(Game game) => string.Join(",", game.State.Battlefield.Where(x => x.Attacking).Select(x => x.Card.Name).Order());


    static ObjectId Grown(Game game, ObjectId id, int by = 1, string kind = "+1/+1")
    {
        game.Emit(new CountersChanged(id, kind, by));
        return id;
    }

    static int Loyalty(Game game, ObjectId walker) => Counters(game, walker, "loyalty");

    static ObjectId Walker(Game game, string name, int loyalty, PlayerId? owner = null)
    {
        var id = Put(game, name, owner);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Loyalty(game, id)));
        Settle(game);
        return id;
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    static bool Is(Game game, ObjectId id, string type) => Now(game, id).Types.Contains(type);

    static ObjectId[] Tap(Game game, params ObjectId[] ids)
    {
        Tire(game, ids);
        return ids;
    }

    /// <summary>Lands of a player that lie there tapped, so that they pay for nothing.</summary>
    static ObjectId[] Lands(Game game, string names, PlayerId? of = null) => Tap(game, [.. names.Split(' ').Select(x => Put(game, x, of))]);

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by);
        game.Emit(new Attached(id, on));
        return id;
    }

    /// <summary>Whether a land can be played by itself now, from wherever it is.</summary>
    static bool Playable(Game game, ObjectId land, PlayerId? by = null)
    {
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).OfType<PlayLand>().Any(x => x.Card == land);
    }

    static ObjectId LandFrom(Game game, ObjectId land)
    {
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().First(x => x.Card == land), P0);
        Settle(game);
        return land;
    }

    /// <summary>These attack what they are told to, and what triggers has resolved.</summary>
    static void AttackAt(Game game, params (ObjectId Attacker, TargetRef At)[] attacks)
    {
        var player = Whose(game, attacks[0].Attacker);
        game.Emit(new StepBegan(Step.DeclareAttackers, player));
        game.Emit(new AttackersDeclared(player, [.. attacks.Select(x => x.Attacker)], attacks.ToImmutableDictionary(x => x.Attacker, x => x.At)));
        Settle(game);
    }

    [Theory]
    [InlineData("Forest Forest", 1)]
    [InlineData("Forest Swamp Island Desert", 3)]
    public void Herd_Migration_makes_a_Beast_for_each_basic_land_type(string lands, int beasts)
    {
        var game = Start();
        Lands(game, lands);
        Lands(game, "Plains Mountain", P1);
        Play(game, "Herd Migration", "{6}{G}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("3/3 Green Creature Beast", beasts)), Made(game));
    }

    [Fact]
    public void Herd_Migration_discarded_finds_a_basic_land_and_gains_three_life()
    {
        var game = Start();
        Only(game, "Ox:2 Desert Swamp Ox:2");
        var it = Held(game, "Herd Migration");
        Pay(game, it, "{1}{G}");
        Assert.Equal((Zone.Graveyard, "Swamp", "23:20", "Swamp", true), (In(game, it), HandOf(game), Lives(game), Offer(game), Shuffled(game)));
        Assert.Contains(game.Log.OfType<Discarded>(), x => x.Card == it);
    }

    [Fact]
    public void Plague_Reaver_eats_your_other_creatures_at_your_end_step_alone()
    {
        var game = Start();
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Foe(game), Stone(game)];
        var it = Play(game, "Plague Reaver", "{2}{B}");
        Assert.Equal("6/5", PT(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, all));
        Turn(game, P0, Step.End);
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", Zone.Battlefield), (Zones(game, all), In(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Plague_Reaver_goes_over_to_the_opponent_at_their_next_upkeep(bool inTheirTurn)
    {
        var game = Start();
        var it = Put(game, "Plague Reaver");
        var theirs = Foe(game);
        if (inTheirTurn) Turn(game, P1);
        Held(game, Trick());
        Assert.False(Offered(game, it));
        Held(game, Trick());
        Pay(game, it, "", settle: false);
        Assert.Equal((Zone.Graveyard, 0, "Trick,Trick"), (In(game, it), Hand(game), GraveOf(game).Replace("Plague Reaver,", "")));
        Settle(game);
        if (inTheirTurn) Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P1), (In(game, it), Whose(game, it)));
        Go(game, Step.End);
        Assert.Equal("Graveyard,Battlefield", Zones(game, theirs, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(P1, Whose(game, it));
    }

    [Theory]
    [InlineData("Creature", "1/1 Black Creature Army Orc")]
    [InlineData("Sorcery", "")]
    public void Moria_Scavenger_draws_for_a_card_and_amasses_for_a_creature_card(string type, string made)
    {
        var game = Start();
        var it = Held(game, "Moria Scavenger");
        game.Emit(new SummoningSicknessCleared(P0));
        As(game, it, "{1}{B}{R}");
        Assert.Equal(("1/4", true, true), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Deathtouch")));
        Assert.False(Offered(game, it));
        Deck(game, "Ox:2 Rune:1:Instant");
        Held(game, type == "Creature" ? Body("Fodder") : Trick(name: "Fodder"));
        Pay(game, it, "{T}");
        Assert.Equal(("Fodder", "Ox", made), (GraveOf(game), HandOf(game), Made(game)));
    }

    [Fact]
    public void Moria_Scavenger_makes_an_Orc_of_the_Army_you_have()
    {
        var game = Start();
        var it = Put(game, "Moria Scavenger");
        var army = Mine(game, 2, 2, "Host", "Zombie Army");
        Foe(game, 2, 2, "Their Host", "Zombie Army");
        Held(game, Body("Fodder"));
        Pay(game, it, "{T}");
        Assert.Equal(("3/3 Green Creature Army Orc Zombie", ""), (Looks(game, army), Made(game)));
    }

    [Theory]
    [InlineData("Mountain", "P0", false)]
    [InlineData("Forest", "P0", true)]
    [InlineData("Mountain", "P1", true)]
    public void Arena_of_Glory_enters_tapped_without_a_Mountain_of_yours(string land, string whose, bool tapped)
    {
        var game = Start();
        Put(game, land, whose == "P0" ? P0 : P1);
        var it = PlayLand(game, "Arena of Glory");
        Assert.Equal((tapped, "R"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Arena_of_Glory_exerted_gives_haste_to_every_creature_spell_its_mana_is_spent_on_until_the_turn_ends()
    {
        var game = Start();
        var it = Put(game, "Arena of Glory");
        ObjectId[] held = [Held(game, Body("One", cost: "{R}")), Held(game, Golem("Two", cost: "{R}{G}")), Held(game, Body("Three", cost: "{R}"))];
        Pay(game, it, "{R}{T}", left: 2);
        void Cast(ObjectId card)
        {
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == card), P0);
            Settle(game);
        }
        Cast(held[0]);
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        Cast(held[1]);
        Assert.Equal(0, game.P0().Pool.Total);
        As(game, held[2], "{R}");
        Assert.Equal("True,True,False", string.Join(",", held.Select(x => Has(game, x, "Haste"))));
        Turn(game, P1, Step.Untap);
        Assert.False(Has(game, held[0], "Haste"));
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, it));
        Turn(game, P1, Step.Untap);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Arena_of_Glory_gives_no_haste_through_a_spell_that_is_no_creature()
    {
        var game = Start();
        var it = Put(game, "Arena of Glory");
        Pay(game, it, "{R}{T}", left: 2);
        var thing = Held(game, Thing("Engine", "{R}{R}", "Artifact"));
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == thing), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 0, false), (In(game, thing), game.P0().Pool.Total, Has(game, thing, "Haste")));
    }

    [Theory]
    [InlineData("Creature", "Hand")]
    [InlineData("Artifact Creature", "Hand")]
    [InlineData("Artifact", "Graveyard")]
    [InlineData("Sorcery", "Graveyard")]
    public void Holistic_Wisdom_returns_a_card_that_shares_a_type_with_the_one_exiled(string types, string zone)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Holistic Wisdom", "{1}{G}{G}");
        var (dead, other) = (Grave(game, Body("Dead")), Grave(game, Thing("Other", "{1}", "Artifact")));
        Grave(game, Body("Theirs"), P1);
        Assert.False(Offered(game, it, "{2}"));
        var fodder = Held(game, Thing("Fodder", "{1}", types.Split(' ')));
        Pay(game, it, "{2}");
        Assert.Equal(("Exile", zone, "Graveyard", "Dead,Other"), (Zones(game, fodder), Zones(game, dead), Zones(game, other), Offer(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Gerrards_Hourglass_Pendant_skips_extra_turns(bool pendant)
    {
        var game = Start();
        if (pendant)
        {
            Turn(game, P1);
            As(game, "Gerrard's Hourglass Pendant", "{1}");
            Assert.Equal(1, On(game, "Gerrard's Hourglass Pendant"));
        }
        else Turn(game, P1);
        game.ExtraTurns.Push(P1);
        game.ExtraTurns.Push(P0);
        var before = game.State.Turn;
        game.Run(before + 1);
        Assert.Equal(pendant ? (P0, false) : (P0, true), game.Log.OfType<TurnBegan>().Where(x => x.Turn == before + 1).Select(x => (x.Player, x.Extra)).Single());
        Assert.Equal(0, pendant ? game.ExtraTurns.Count : game.ExtraTurns.Count - 1);
    }

    [Fact]
    public void Gerrards_Hourglass_Pendant_returns_tapped_what_went_from_the_battlefield_to_your_graveyard_this_turn()
    {
        var game = Start();
        var it = Put(game, "Gerrard's Hourglass Pendant");
        var old = Mine(game, name: "Old");
        Dies(game, old);
        Turn(game, P1);
        ObjectId[] back = [Mine(game), Stone(game), Charm(game), Put(game, "Forest")];
        var walker = Walker(game, "Jace Beleren", 3);
        var theirs = Foe(game);
        foreach (var id in back.Append(walker).Append(theirs)) Dies(game, id);
        var discarded = Grave(game, Body("Discarded"));
        Pay(game, it, "{4}{T}", settle: false);
        Assert.Equal(Zone.Exile, In(game, it));
        Settle(game);
        Assert.Equal("Battlefield,Battlefield,Battlefield,Battlefield,Graveyard,Graveyard,Graveyard,Graveyard", Zones(game, [.. back, walker, theirs, discarded, old]));
        Assert.All(back, x => Assert.True(Tapped(game, x)));
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 2)]
    public void Tekuthal_Inquiry_Dominus_proliferates_twice_for_you_alone(bool yours, int counters)
    {
        var game = Start(new Do("Mine|Two"), new Do("Mine|Two"));
        var it = Play(game, "Tekuthal, Inquiry Dominus", "{2}{U}{U}");
        Assert.Equal(("3/5", true), (PT(game, it), Has(game, it, "Flying")));
        var (mine, two) = (Grown(game, Mine(game)), Grown(game, Mine(game, name: "Two"), 1, "charge"));
        As(game, "Steady Progress", "{2}{U}", by: yours ? P0 : P1);
        Assert.Equal((counters, counters), (Counters(game, mine), Counters(game, two, "charge")));
    }

    [Theory]
    [InlineData("{1}{U}{U}", 20)]
    [InlineData("{1}{U}", 18)]
    [InlineData("{1}", 16)]
    public void Tekuthal_Inquiry_Dominus_takes_three_counters_from_among_your_other_permanents_to_be_indestructible(string mana, int life)
    {
        var game = Start();
        var it = Grown(game, Put(game, "Tekuthal, Inquiry Dominus"), 3);
        ObjectId[] others = [Grown(game, Charm(game), 3, "charge"), Grown(game, Put(game, "Forest"), 3, "charge"), Grown(game, Foe(game), 3)];
        Tire(game, others[1]);
        Grown(game, Mine(game), 1);
        Grown(game, Stone(game), 1, "charge");
        Assert.False(Offered(game, it, "{1}{U}{U}"));
        var walker = Walker(game, "Jace Beleren", 3);
        Assert.False(Offered(game, it));
        Pay(game, it, mana, x: true);
        var left = game.State.Battlefield.Where(x => x.Controller == P0 && x.Id != it && !others.Contains(x.Id)).Sum(x => (x.Counters ?? ImmutableDictionary<string, int>.Empty).Values.Sum());
        Assert.Equal((life, 1, true, 3, 2), (Life(game), Counters(game, it, "indestructible"), Has(game, it, "Indestructible"), Counters(game, it), left));
        Assert.All(others, x => Assert.Equal(3, game.State.Object(x).Counters.Values.Sum()));
    }

    [Fact]
    public void Spike_Rogue_moves_counters_to_and_from_itself()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Spike Rogue", "{1}{G}{G}");
        var mine = Mine(game);
        Grown(game, Foe(game), 2);
        Assert.Equal("2/2", PT(game, it));
        Pay(game, it, "{2}", "counter on target creature");
        Assert.Equal(("1/1", "3/3"), (PT(game, it), PT(game, mine)));
        Count(game, mine, "+1/+1", 1);
        Pay(game, it, "{2}", "from a creature you control");
        Assert.Equal(("2/2", "3/3", "Mine,Spike Rogue"), (PT(game, it), PT(game, mine), Offer(game)));
    }

    [Fact]
    public void Myojin_of_Grim_Betrayal_has_its_counter_only_when_cast_from_the_hand()
    {
        var game = Start();
        var it = Play(game, "Myojin of Grim Betrayal", "{5}{B}{B}{B}");
        Assert.Equal(("5/2", 1, true), (PT(game, it), Counters(game, it, "indestructible"), Has(game, it, "Indestructible")));
        var put = Enter(game, "Myojin of Grim Betrayal", P1);
        Assert.Equal((0, false), (Counters(game, put, "indestructible"), Offered(game, put, by: P1)));
    }

    [Fact]
    public void Myojin_of_Grim_Betrayal_takes_every_creature_card_that_came_to_a_graveyard_this_turn()
    {
        var game = Start();
        ObjectId[] old = [Grave(game, Body("Old")), Grave(game, Body("Old Foe"), P1)];
        var it = Grown(game, Put(game, "Myojin of Grim Betrayal"), 1, "indestructible");
        Turn(game, P1);
        var (mine, foe) = (Mine(game), Foe(game));
        Dies(game, mine);
        Dies(game, foe);
        ObjectId[] fresh = [mine, foe, Grave(game, Body("Discarded")), Deck(game, "Milled:2", P1)[0]];
        game.MoveToZone(fresh[3], Zone.Graveyard);
        var spell = Grave(game, Trick());
        Pay(game, it, "");
        Assert.Equal(("Battlefield,Battlefield,Battlefield,Battlefield", "Graveyard,Graveyard,Graveyard", 0), (Zones(game, fresh), Zones(game, [.. old, spell]), Counters(game, it, "indestructible")));
        Assert.All(fresh, x => Assert.Equal(P0, Whose(game, x)));
    }

    [Fact]
    public void Heart_of_Kiran_is_crewed_with_power_three_or_with_a_loyalty_counter()
    {
        var game = Start();
        var it = Play(game, "Heart of Kiran", "{2}");
        Mine(game);
        Walker(game, "Jace Beleren", 3, P1);
        Assert.Equal((false, "Colorless Artifact Vehicle"), (Offered(game, it), Looks(game, it)));
        var walker = Walker(game, "Jace Beleren", 3);
        Pay(game, it, "");
        Assert.Equal((2, "4/4 Colorless Artifact Creature Vehicle", true, true), (Loyalty(game, walker), Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Vigilance")));
        Assert.NotEmpty(Abilities(game, walker));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, it));
        game.MoveToZone(walker, Zone.Exile);
        var strong = Mine(game, 3, 3, "Strong");
        Pay(game, it, "");
        Assert.Equal(("4/4 Colorless Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, strong)));
    }

    [Theory]
    [InlineData(3, "Ox,Ox")]
    [InlineData(0, "")]
    public void Tom_Bert_and_William_draw_the_power_of_another_creature_then_discard(int power, string hand)
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Tom, Bert, and William", "{3}{B}{G}");
        Assert.False(Offered(game, it, "{1}"));
        Foe(game);
        var mine = Mine(game, power, 4);
        if (power == 3) Deck(game, "Ox:1 Junk:1 Ox:1");
        else Held(game, Body("Junk"));
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, hand, Zone.Battlefield), (In(game, mine), HandOf(game), In(game, it)));
        Assert.Contains("Junk", GraveOf(game));
    }

    [Fact]
    public void Tom_Bert_and_William_turn_to_stone_when_they_die_and_die_for_good_after_that()
    {
        var game = Start();
        var it = Put(game, "Tom, Bert, and William");
        Assert.Equal("5/5 Black Green Creature Troll", Looks(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, "Black Green Artifact"), (In(game, it), Looks(game, it)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("Black Green Artifact", Looks(game, it));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Pyre_of_Heroes_finds_a_creature_of_a_shared_type_one_dearer()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Pyre of Heroes", "{2}");
        Mine(game, type: "Bear Scout");
        ObjectId[] cards = [.. new[] { Body("Same", type: "Bear"), Body("Goblin", type: "Goblin", cost: "{2}{G}"), Body("Dear", cost: "{3}{G}"), Body("Right", type: "Scout Elf", cost: "{2}{G}"), Body("Right Too", cost: "{G}{G}{G}"), Thing("Rock", "{3}", "Artifact") }.Select(x => Top(game, x))];
        Say(game, "", "Right");
        Say(game, "sacrifice", "Mine");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Right,Right Too", "Battlefield", true), (Offer(game), Zones(game, cards[3]), Shuffled(game)));
        Assert.Equal("Mine", GraveOf(game));
    }

    [Theory]
    [InlineData("Lazotep Quarry")]
    [InlineData("Desert")]
    public void Lazotep_Quarry_makes_a_black_Zombie_of_a_creature_card_with_mana_value_X(string desert)
    {
        var game = Start(new Do(desert));
        var it = PlayLand(game, "Lazotep Quarry");
        Assert.Equal("C", TapsFor(game, it));
        Lands(game, "Desert");
        var (right, wrong) = (Grave(game, Body("Right", 1, 1, "Elf", "{2}{G}", "Trample")), Grave(game, Body("Wrong", cost: "{3}{G}")));
        Grave(game, Body("Theirs", cost: "{2}{G}"), P1);
        Say(game, "Choose X", "3");
        OnlyAsASorcery(game, it, "{5}", "exile");
        Pay(game, it, "{5}{T}", "exile", x: true);
        var token = Assert.Single(Tokens(game));
        Assert.Equal(("Exile,Graveyard", "Right", "4/4 Black Creature Zombie", true, desert), (Zones(game, right, wrong), token.Card.Name, Looks(game, token.Id), Has(game, token.Id, "Trample"), GraveOf(game).Replace("Wrong", "").Trim(',')));
        Assert.Equal(1, On(game, desert == "Desert" ? "Lazotep Quarry" : "Desert"));
    }

    [Fact]
    public void Lazotep_Quarry_turns_a_creature_into_mana()
    {
        var game = Start(new Do(says: "Blue"));
        var it = Put(game, "Lazotep Quarry");
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("any color"));
        var mine = Mine(game);
        Pay(game, it, "{T}", "any color", left: 1);
        Assert.Equal((Zone.Graveyard, 1, true), (In(game, mine), game.P0().Pool.Colored.GetValueOrDefault(Color.Blue), Tapped(game, it)));
    }

    [Theory]
    [InlineData("{1}{G}", "Gold,Hybrid", "Gold", "{G}{W}")]
    [InlineData("{2}", "Blue,Green", "Blue", "{U}")]
    public void Evolving_Door_casts_a_creature_with_one_color_more_for_its_cost(string sacrificed, string offered, string pick, string cost)
    {
        var game = Start(new Do(pick));
        var it = Play(game, "Evolving Door", "{2}{G}");
        var mine = Mine(game, name: "Fodder", cost: sacrificed);
        foreach (var (name, mana) in new[] { ("Gold", "{G}{W}"), ("Hybrid", "{R/W}{1}"), ("Blue", "{U}"), ("Green", "{1}{G}"), ("Three", "{G}{W}{U}"), ("None", "{2}") })
            Top(game, name == "Hybrid" ? Body(name, cost: mana) with { Colors = [Color.Red, Color.White] } : Body(name, cost: mana));
        Top(game, Thing("Spell", "{G}{W}", "Instant"));
        OnlyAsASorcery(game, it, "{1}");
        foreach (var land in new[] { "Forest", "Plains", "Island" }) Put(game, land);
        Pay(game, it, "{1}{T}", x: true);
        Assert.Equal((Zone.Graveyard, offered, 1), (In(game, mine), Offer(game), On(game, pick)));
        Assert.Equal(Symbols(cost).Count, game.State.Battlefield.Count(x => x.Tapped && Is(game, x.Id, "Land")));
    }

    [Fact]
    public void Evolving_Door_offers_only_the_card_it_has_just_exiled()
    {
        var game = Start(new Do("Gold"));
        var it = Put(game, "Evolving Door");
        Mine(game);
        Mine(game);
        var cards = new[] { "Gold", "Second" }.Select(x => Top(game, Body(x, cost: "{0}") with { Colors = [Color.Green, Color.White] })).ToArray();
        Say(game, "cast", "no");
        Pay(game, it, "{1}{T}");
        Assert.Equal("Exile,Library", Zones(game, cards));
        Assert.False(CanCast(game, cards[0]));
        game.Emit(new Untapped(it));
        Of(game).Picks.Clear();
        Pay(game, it, "{1}{T}");
        Assert.Equal("Exile,Battlefield", Zones(game, cards));
    }

    [Theory]
    [InlineData("Friend", "Battlefield,Battlefield")]
    [InlineData("", "Battlefield,Graveyard")]
    public void Slimefoot_and_Squee_come_back_for_a_Saproling_with_another(string pick, string zones)
    {
        var game = Start();
        var it = Play(game, "Slimefoot and Squee", "{B}{R}{G}");
        Assert.Equal(("3/3", "1/1 Green Creature Saproling"), (PT(game, it), Made(game)));
        Attack(game, it);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        Dies(game, it);
        Turn(game, P0);
        var friend = Grave(game, Body("Friend"));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        OnlyAsASorcery(game, it, "{1}{B}{R}{G}");
        Say(game, "target", pick);
        Pay(game, it, "{1}{B}{R}{G}", settle: false);
        Assert.Single(Tokens(game));
        Settle(game);
        Assert.Equal((zones, 2, "Friend"), (Zones(game, it, friend), Tokens(game).Count, Offer(game, "target")));
    }

    [Fact]
    public void Slimefoot_and_Squee_need_a_Saproling_and_stay_dead_when_their_target_is_gone()
    {
        var game = Start(new Do("Friend"));
        var it = Grave(game, "Slimefoot and Squee");
        var friend = Grave(game, Body("Friend"));
        Mine(game);
        Assert.False(Offered(game, it, "{1}{B}{R}{G}"));
        var sap = Mine(game, type: "Saproling");
        Pay(game, it, "{1}{B}{R}{G}", settle: false);
        game.MoveToZone(friend, Zone.Exile);
        Settle(game);
        Assert.Equal("Graveyard,Exile,Graveyard", Zones(game, it, friend, sap));
    }

    [Fact]
    public void Pyxis_of_Pandemonium_hides_cards_and_lets_the_permanents_among_them_out()
    {
        var game = Start();
        var it = Play(game, "Pyxis of Pandemonium", "{1}");
        var other = Put(game, "Pyxis of Pandemonium", P1);
        var mine = Deck(game, "Ox:5 Rune:1:Sorcery Engine:3:Artifact Forest");
        var theirs = Deck(game, "Elk:5 Plains Spell:1:Instant Rest:1", P1);
        for (var i = 0; i < 3; i++)
        {
            Pay(game, it, "{T}", "top card");
            game.Emit(new Untapped(it));
        }
        Assert.Equal("Exile,Exile,Exile,Library,Exile,Exile,Exile,Library", Zones(game, [.. mine, .. theirs]));
        Assert.All(mine[..3].Concat(theirs[..3]), x => Assert.Equal((true, false, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        game.Emit(new PriorityGiven(P1));
        game.Take(Abilities(game, other, P1).First(x => x.Text.Contains("top card")), P1);
        Settle(game);
        Pay(game, it, "{7}{T}", "face up");
        Assert.Equal("Battlefield,Exile,Battlefield,Exile,Battlefield,Battlefield,Exile,Exile", Zones(game, [.. mine, .. theirs]));
        Assert.Equal((Zone.Graveyard, P0, P1, P1), (In(game, it), Whose(game, mine[0]), Whose(game, theirs[0]), Whose(game, theirs[1])));
        Assert.Equal("False,True,False,True", string.Join(",", new[] { mine[1], mine[3], theirs[2], theirs[3] }.Select(x => game.State.Object(x).FaceDown)));
    }

    [Fact]
    public void Magus_of_the_Balance_levels_lands_hands_and_creatures()
    {
        var game = Start(new Do("Forest|Card|Mine"), new Do("Island|Keep|Foe"));
        var it = Play(game, "Magus of the Balance", "{1}{W}");
        Lands(game, "Forest");
        Lands(game, "Plains Island Swamp", P1);
        foreach (var name in new[] { "Card", "Second" }) Held(game, Trick(name: name));
        foreach (var name in new[] { "Lose", "Keep", "Third" }) Held(game, Trick(name: name), P1);
        Mine(game);
        Mine(game, name: "Mine Too");
        Foe(game, name: "Foe Too");
        Foe(game);
        Foe(game, name: "Foe Three");
        Stone(game, P1);
        Pay(game, it, "{4}{W}{T}");
        Assert.Equal(("Forest,Mine,Mine Too", "Foe,Island,Stone"), (Board(game), Board(game, P1).Replace("Foe Too,", "").Replace("Foe Three,", "")));
        Assert.Equal((2, 2, "Card,Second", 2), (On(game, "Mine") + On(game, "Mine Too"), game.State.Battlefield.Count(x => x.Controller == P1 && Now(game, x.Id).IsCreature), HandOf(game), Hand(game, P1)));
        Assert.Contains("Keep", HandOf(game, P1));
    }

    [Fact]
    public void Magus_of_the_Balance_sacrificed_leaves_you_without_a_creature_and_them_too()
    {
        var game = Start();
        var it = Put(game, "Magus of the Balance");
        var foe = Foe(game);
        Lands(game, "Forest Forest");
        Held(game, Trick());
        Pay(game, it, "{4}{W}{T}");
        Assert.Equal((Zone.Graveyard, "", "", 0), (In(game, foe), Board(game), Board(game, P1), Hand(game)));
    }

    [Fact]
    public void Dungeoneers_Pack_gives_the_initiative_three_life_a_card_and_a_Treasure()
    {
        var game = Start();
        var it = Play(game, "Dungeoneer's Pack", "{3}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Only(game, "Ox:2 Swamp Ox:2");
        OnlyAsASorcery(game, it, "{2}");
        Pay(game, it, "{2}{T}");
        Assert.Equal((P0, 1, "23:20", "Ox,Swamp", "Colorless Artifact Treasure", Zone.Graveyard), (game.State.Initiative, game.P0().DungeonRoom, Lives(game), HandOf(game), Made(game), In(game, it)));
        Assert.Equal("Undercity", game.P0().Dungeon ?? "Undercity");
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(2, 3)]
    public void Magus_of_the_Mind_plays_a_card_more_than_the_spells_of_the_turn_for_nothing(int spells, int exiled)
    {
        var game = Start();
        ObjectId it;
        if (spells == 0) it = Put(game, "Magus of the Mind");
        else
        {
            it = Play(game, "Magus of the Mind", "{4}{U}{U}");
            As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        }
        var cards = Only(game, "Ox:3 Rune:4:Sorcery Forest Swamp");
        Pay(game, it, "{U}{T}");
        var gone = cards.Where(x => In(game, x) == Zone.Exile).ToArray();
        Assert.Equal((exiled, Zone.Graveyard, true), (gone.Length, In(game, it), Shuffled(game)));
        Pool(game, "");
        Assert.All(gone, x => Assert.True(Is(game, x, "Land") ? Playable(game, x) : For(game, x, "")));
        if (spells == 0) return;
        var land = gone.First(x => Is(game, x, "Land"));
        LandFrom(game, land);
        Assert.Equal(Zone.Battlefield, In(game, land));
        Turn(game, P1);
        Turn(game, P0);
        Assert.All(gone.Where(x => x != land), x => Assert.False(Is(game, x, "Land") ? Playable(game, x) : For(game, x, "")));
    }

    [Fact]
    public void Keys_to_the_House_finds_a_basic_land()
    {
        var game = Start();
        var it = Play(game, "Keys to the House", "{1}");
        Only(game, "Ox:2 Desert Swamp");
        Pay(game, it, "{1}{T}", "search");
        Assert.Equal(("Swamp", Zone.Graveyard, true), (HandOf(game), In(game, it), Shuffled(game)));
    }

    [Theory]
    [InlineData("Unlock Dim", "Both")]
    [InlineData("Lock Polluted", "")]
    public void Keys_to_the_House_opens_or_shuts_a_door(string does, string doors)
    {
        var game = Start();
        var it = Put(game, "Keys to the House");
        var theirs = Put(game, "Polluted Cistern // Dim Oubliette", P1);
        Assert.False(Offered(game, it, "{3}", "door"));
        var room = Play(game, "Polluted Cistern // Dim Oubliette", "{1}{B}");
        OnlyAsASorcery(game, it, "{3}", "door");
        Say(game, "door", does);
        var dead = Grave(game, Body("Dead"));
        Only(game, "Rune:1:Sorcery Rune:1:Sorcery Rune:1:Sorcery Rune:1:Sorcery");
        Pay(game, it, "{3}{T}", "door");
        Assert.Equal((doors, Zone.Graveyard, doors == "Both" ? Zone.Battlefield : Zone.Graveyard), (game.State.Object(room).Chosen(Game.DoorsChoice) ?? "", In(game, it), In(game, dead)));
        Assert.Equal(["Lock Polluted Cistern", "Unlock Dim Oubliette"], Of(game).Asked.OfType<ChooseOne>().Single().Options.Order());
        Assert.Null(game.State.Object(theirs).Chosen(Game.DoorsChoice));
        Mana(game);
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(doors == "Both" ? 0 : 2, game.LegalActions(P0).OfType<UnlockDoor>().Count(x => x.Room == room));
    }

    [Fact]
    public void Urborg_Panther_destroys_a_creature_that_blocks_it()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Urborg Panther", "{2}{B}");
        var other = Mine(game, name: "Other");
        var (foe, second, idle) = (Foe(game, 1, 1), Foe(game, 1, 1, "Second"), Foe(game, 1, 1, "Idle"));
        Assert.False(Offered(game, it, "{B}"));
        Declare(game, it, other);
        Assert.False(Offered(game, it, "{B}"));
        Blocks(game, (foe, it), (second, other));
        Pay(game, it, "{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, it, foe, second, idle));
    }

    [Fact]
    public void Urborg_Panther_with_its_two_companions_calls_the_Spirit_of_the_Night()
    {
        var game = Start();
        var it = Put(game, "Urborg Panther");
        var shadow = Put(game, "Feral Shadow");
        Put(game, "Breathstealer", P1);
        Only(game, "Ox:1 Ox:1");
        var spirit = Top(game, "Spirit of the Night");
        Assert.False(Offered(game, it, "", "Spirit of the Night"));
        var stealer = Put(game, "Breathstealer");
        Pay(game, it, "", "Spirit of the Night");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", true), (Zones(game, it, shadow, stealer, spirit), Shuffled(game)));
    }

    [Fact]
    public void Zack_Fair_leaves_his_counters_and_a_sword_to_a_creature_of_yours()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Zack Fair", "{W}");
        Assert.Equal("1/2", PT(game, it));
        Grown(game, Grown(game, it, 1), 1, "flying");
        var (mine, foe) = (Mine(game), Foe(game));
        ObjectId[] worn = [Wear(game, "Bonesplitter", it), Wear(game, "Short Sword", it)];
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, true, 2, 1, true), (In(game, it), Has(game, mine, "Indestructible"), Counters(game, mine), Counters(game, mine, "flying"), Has(game, mine, "Flying")));
        Assert.Equal(1, worn.Count(x => game.State.Object(x).AttachedTo == mine));
        Assert.Equal(1, worn.Count(x => game.State.Object(x).AttachedTo is null));
        Assert.DoesNotContain("Foe", Offer(game, "target") ?? "");
        Turn(game, P1);
        Assert.Equal((false, 2), (Has(game, mine, "Indestructible"), Counters(game, mine)));
    }

    [Fact]
    public void Vile_Requiem_destroys_a_nonblack_creature_for_each_verse_even_one_that_would_regenerate()
    {
        var game = Start();
        var it = Play(game, "Vile Requiem", "{2}{B}{B}");
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Counters(game, it, "verse"));
        Of(game).Picks.Clear();
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2, Counters(game, it, "verse"));
        var troll = Put(game, "Uthden Troll", P1);
        var (foe, black, spared) = (Foe(game), Foe(game, name: "Black", cost: "{B}"), Foe(game, name: "Spared"));
        Say(game, "target", "Uthden Troll|Foe|Spared");
        Use(game, troll, "Regenerate", P1);
        Pay(game, it, "{1}{B}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield,Graveyard", Zones(game, troll, foe, black, spared, it));
        Assert.Equal("Foe,Spared,Uthden Troll", Offer(game, "target"));
    }

    [Theory]
    [InlineData("Mine", "Foe", "Foe,Golem")]
    [InlineData("My Golem", "Stone", "Foe,Golem,Stone")]
    [InlineData("Forest", "Swamp", "Swamp")]
    public void Gauntlets_of_Chaos_exchanges_two_permanents_that_share_a_type_and_destroys_their_Auras(string mine, string theirs, string offered)
    {
        var game = Start(new Do($"{mine}|{theirs}"));
        var it = Play(game, "Gauntlets of Chaos", "{5}");
        Mine(game);
        if (mine == "My Golem") Put(game, Golem(mine), P0);
        if (mine == "Mine") Put(game, Golem(), P1);
        Lands(game, "Forest");
        Lands(game, "Swamp", P1);
        Stone(game, P1);
        Charm(game, P1);
        Foe(game);
        if (mine == "My Golem") Put(game, Golem(), P1);
        var (give, take) = (game.State.Battlefield.First(x => x.Card.Name == mine && x.Controller == P0).Id, game.State.Battlefield.First(x => x.Card.Name == theirs && x.Controller == P1).Id);
        var aura = mine == "Mine" ? Wear(game, "Pacifism", give, P1) : default;
        Pay(game, it, "{5}");
        Assert.Equal((P1, P0, Zone.Graveyard, offered), (Whose(game, give), Whose(game, take), In(game, it), Offer(game)));
        if (mine == "Mine") Assert.Equal(Zone.Graveyard, In(game, aura));
        Turn(game, P1);
        Assert.Equal((P1, P0), (Whose(game, give), Whose(game, take)));
    }

    [Fact]
    public void Gauntlets_of_Chaos_does_nothing_when_a_target_is_gone()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Put(game, "Gauntlets of Chaos");
        var (mine, foe) = (Mine(game), Foe(game));
        var aura = Wear(game, "Pacifism", mine, P1);
        Pay(game, it, "{5}", settle: false);
        game.MoveToZone(foe, Zone.Hand);
        Settle(game);
        Assert.Equal((P0, Zone.Battlefield), (Whose(game, mine), In(game, aura)));
    }

    [Fact]
    public void Grimoire_Thief_exiles_face_down_as_it_is_tapped_and_counters_spells_of_those_names()
    {
        var game = Start();
        var it = Play(game, "Grimoire Thief", "{U}{U}");
        var cards = Deck(game, "Ox:3 Rune:1:Instant Elk:2 Rest:1", P1);
        Assert.Equal("Grimoire Thief", Declare(game, it));
        Assert.Equal("Exile,Exile,Exile,Library", Zones(game, cards));
        Assert.All(cards[..3], x => Assert.Equal((true, true, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P0), game.State.Object(x).IsKnownTo(P1))));
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Turn(game, P1);
        ObjectId[] spells = [As(game, Trick(name: "Rune"), "{1}", by: P1, settle: false), As(game, Trick("{1}", "Instant", "Rune"), "{1}", settle: false), As(game, Trick("{1}", "Instant", "Trick"), "{1}", settle: false), As(game, Trick("{1}", "Instant", "Rest"), "{1}", settle: false)];
        Pay(game, it, "{U}", settle: false);
        ResolveTop(game);
        Assert.Equal(("Graveyard,Graveyard,Stack,Stack", Zone.Graveyard), (Zones(game, spells), In(game, it)));
        Assert.All(cards[..3], x => Assert.Equal((Zone.Exile, false), (In(game, x), game.State.Object(x).FaceDown)));
    }

    [Fact]
    public void Cliffside_Rescuer_protects_a_permanent_from_your_opponents()
    {
        var game = Start(new Do("Mine"), new Do("Mine|Other"));
        var it = Play(game, "Cliffside Rescuer", "{1}{W}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game, 5, 5));
        Assert.True(Has(game, it, "Vigilance"));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "Cliffside Rescuer,Mine,Other"), (In(game, it), Offer(game)));
        As(game, "Giant Growth", "{G}");
        Assert.Equal("5/5", PT(game, mine));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("Battlefield,Graveyard", Zones(game, mine, other));
        Declare(game, mine);
        Assert.Equal("", Blocks(game, (foe, mine)));
        Go(game, Step.EndCombat);
        Hit(game, foe, mine, 9);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Turn(game, P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(2, game.State.Object(mine).Damage + (In(game, mine) == Zone.Graveyard ? 2 : 0));
    }

    [Fact]
    public void Floating_Shield_guards_its_bearer_from_a_color_and_then_another_creature()
    {
        var game = Start(new Do("Mine", says: "White"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var it = Play(game, "Floating Shield", "{2}{W}");
        Assert.Equal((mine, Zone.Battlefield, true, false), (game.State.Object(it).AttachedTo, In(game, it), Has(game, mine, "ProtectionFromWhite"), Has(game, mine, "ProtectionFromRed")));
        Say(game, "target", "Other");
        Pay(game, it, "");
        Assert.Equal((Zone.Graveyard, false, true, false), (In(game, it), Has(game, mine, "ProtectionFromWhite"), Has(game, other, "ProtectionFromWhite"), Has(game, other, "ProtectionFromRed")));
        Turn(game, P1);
        Assert.False(Has(game, other, "ProtectionFromWhite"));
    }

    [Theory]
    [InlineData("Mine|Two", 13, "Exile,Exile,Battlefield,Exile")]
    [InlineData("Mine", 17, "Exile,Battlefield,Battlefield,Exile")]
    [InlineData("", 20, "Battlefield,Battlefield,Battlefield,Exile")]
    public void Sword_of_the_Ages_deals_the_power_of_the_creatures_given_with_it(string given, int life, string zones)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Sword of the Ages", "{6}");
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        ObjectId[] all = [Grown(game, Mine(game), 1), Mine(game, 4, 4, "Two"), Mine(game, 5, 5, "Kept")];
        Say(game, "sacrifice", given);
        Pay(game, it, "{T}");
        Assert.Equal((life, zones), (Life(game, P1), Zones(game, [.. all, it])));
    }

    [Fact]
    public void The_Filigree_Sylex_destroys_by_its_oil()
    {
        var game = Start();
        var it = Play(game, "The Filigree Sylex", "{2}");
        ObjectId[] all = [Foe(game, cost: "{G}"), Put(game, Thing("Jewel", "{1}", "Artifact"), P0), Foe(game, name: "Two"), Put(game, "Forest"), Token(game)];
        Pay(game, it, "{T}", "put an oil");
        Assert.Equal(1, Counters(game, it, "oil"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "destroy each");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield,Battlefield", Zone.Graveyard), (Zones(game, all), In(game, it)));
    }

    [Theory]
    [InlineData("P1", "20:10")]
    [InlineData("Foe", "20:20")]
    public void The_Filigree_Sylex_deals_ten_for_ten_oil_counters_from_among_your_permanents(string target, string lives)
    {
        var game = Start(new Do(target));
        var it = Grown(game, Put(game, "The Filigree Sylex"), 3, "oil");
        var (land, mine, theirs) = (Grown(game, Put(game, "Forest"), 4, "oil"), Grown(game, Mine(game), 2, "oil"), Grown(game, Foe(game, 9, 10), 5, "oil"));
        Grown(game, mine, 3);
        Assert.False(Offered(game, it, "", "ten oil"));
        Grown(game, mine, 1, "oil");
        Pay(game, it, "{T}", "ten oil");
        Assert.Equal((lives, Zone.Graveyard, 0, 0, 3), (Lives(game), In(game, it), Counters(game, land, "oil"), Counters(game, mine, "oil"), Counters(game, mine)));
        Assert.Equal(target == "Foe" ? Zone.Graveyard : Zone.Battlefield, In(game, theirs));
    }

    [Fact]
    public void Apothecary_White_brings_Food_to_an_attack_on_a_player_and_people_for_Food()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Apothecary White", "{3}{W}");
        var mine = Mine(game);
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Vigilance")));
        Attack(game, it, mine);
        Assert.Equal("Colorless Artifact Food", Made(game));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        var walker = Walker(game, "Jace Beleren", 3, P1);
        AttackAt(game, (it, TargetRef.Of(walker)));
        Assert.Single(Tokens(game));
        game.Emit(new CombatEnded());
        foreach (var _ in new[] { 1, 2 }) Put(game, Thing("Snack", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        Put(game, Thing("Snack", "{1}", "Artifact") with { Subtypes = ["Food"] }, P1);
        Pay(game, it, "{W}{T}", x: true);
        Assert.Equal("1/1 White Creature Human, 1/1 White Creature Human, Colorless Artifact Food", Made(game));
        Assert.Equal(2, game.State.Battlefield.Count(x => x.Tapped && Now(game, x.Id).Subtypes.Contains("Food")));
    }

    [Fact]
    public void Apothecary_White_gives_no_Food_for_an_attack_on_a_planeswalker_alone()
    {
        var game = Start();
        var it = Put(game, "Apothecary White");
        AttackAt(game, (it, TargetRef.Of(Walker(game, "Jace Beleren", 3, P1))));
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Swamp", false)]
    [InlineData("Mountain", false)]
    [InlineData("Forest", true)]
    public void Dalkovan_Encampment_enters_tapped_without_a_Swamp_or_Mountain(string land, bool tapped)
    {
        var game = Start();
        Put(game, "Swamp", P1);
        Put(game, land);
        var it = PlayLand(game, "Dalkovan Encampment");
        Assert.Equal((tapped, "W"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Dalkovan_Encampment_sends_two_Warriors_along_with_each_attack_this_turn()
    {
        var game = Start();
        var it = Put(game, "Dalkovan Encampment");
        var mine = Mine(game);
        Pay(game, it, "{2}{W}{T}");
        Assert.Empty(Tokens(game));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal("Mine", Declare(game, mine)[..4]);
        Assert.Equal("1/1 Red Creature Warrior, 1/1 Red Creature Warrior", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped && x.Attacking));
        Blocks(game);
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal(4, Tokens(game).Count);
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, mine);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(1, "Mine", "True,False,False")]
    [InlineData(2, "Mine|Two|Three", "True,True,False")]
    public void Agility_Bobblehead_gives_haste_and_evasion_to_a_creature_for_each_Bobblehead(int heads, string picks, string hasty)
    {
        var game = Start(new Do(picks));
        var it = Play(game, "Agility Bobblehead", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        if (heads == 2) Tire(game, Put(game, "Endurance Bobblehead"));
        Put(game, "Endurance Bobblehead", P1);
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Mine(game, name: "Three")];
        var (slow, quick) = (Foe(game), Foe(game, name: "Quick", keywords: "Haste"));
        Pay(game, it, "{3}{T}", "up to x");
        Assert.Equal(hasty, string.Join(",", all.Select(x => Has(game, x, "Haste"))));
        Declare(game, all);
        Assert.Equal("Foe,Quick", string.Join(",", Blocks(game, (slow, all[0]), (slow, all[2]), (quick, all[0])).Split(',').Order()));
        Assert.Equal((all[2], all[0]), (game.State.Object(slow).Blocking, game.State.Object(quick).Blocking));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "Haste"));
    }

    [Fact]
    public void Endurance_Bobblehead_hardens_as_many_creatures_as_there_were_Bobbleheads_when_it_was_activated()
    {
        var game = Start(new Do("Mine|Two|Three"));
        var it = Play(game, "Endurance Bobblehead", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        var second = Tap(game, Put(game, "Agility Bobblehead"))[0];
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Mine(game, name: "Three")];
        Foe(game);
        OnlyAsASorcery(game, it, "{3}", "up to x");
        Pay(game, it, "{3}{T}", "up to x", settle: false);
        game.MoveToZone(second, Zone.Graveyard);
        Settle(game);
        Assert.Equal("3/2 True,3/2 True,2/2 False", string.Join(",", all.Select(x => $"{PT(game, x)} {Has(game, x, "Indestructible")}")));
        Turn(game, P1);
        Assert.Equal("2/2 False", $"{PT(game, all[0])} {Has(game, all[0], "Indestructible")}");
    }

    [Theory]
    [InlineData(2, 2, 0, "P0", 1)]
    [InlineData(2, 3, 0, "P0", 0)]
    [InlineData(2, 3, 1, "P0", 0)]
    [InlineData(2, 1, 0, "P0", 0)]
    [InlineData(2, 2, 0, "P1", 0)]
    public void Taii_Wakeen_Perfect_Shot_draws_for_damage_that_equals_the_toughness(int power, int toughness, int before, string by, int cards)
    {
        var game = Start(new Do("Foe"), new Do("Foe"));
        var it = Play(game, "Taii Wakeen, Perfect Shot", "{R}{W}");
        Assert.Equal("2/3", PT(game, it));
        var foe = Foe(game, power, toughness);
        if (before > 0) game.Emit(new DamageDealt(null, TargetRef.Of(foe), before, false));
        As(game, "Shock", "{R}", by: by == "P0" ? P0 : P1);
        Assert.Equal(cards, Hand(game));
    }

    [Fact]
    public void Taii_Wakeen_Perfect_Shot_draws_nothing_for_combat_damage()
    {
        var game = Start();
        Put(game, "Taii Wakeen, Perfect Shot");
        var (mine, foe) = (Mine(game), Foe(game));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((Zone.Graveyard, 0), (In(game, foe), Hand(game)));
    }

    [Fact]
    public void Taii_Wakeen_Perfect_Shot_adds_X_to_your_noncombat_damage_this_turn()
    {
        var game = Start(new Do("P1", number: 2), new Do("P0"));
        var it = Put(game, "Taii Wakeen, Perfect Shot");
        Pay(game, it, "{2}{T}", x: true);
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:16", Lives(game));
        var mine = Mine(game);
        Fight(game, [mine]);
        Assert.Equal("18:14", Lives(game));
        Say(game, "target", "Foe");
        Foe(game, 1, 4);
        As(game, "Shock", "{R}");
        Assert.Equal(1, Hand(game));
        Turn(game, P1);
        Say(game, "target", "P1");
        As(game, "Shock", "{R}");
        Assert.Equal("18:12", Lives(game));
    }

    [Fact]
    public void Goblin_Goliath_brings_a_Goblin_and_doubles_your_damage_to_the_opponent_this_turn()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Play(game, "Goblin Goliath", "{4}{R}{R}");
        Assert.Equal(("5/4", "1/1 Red Creature Goblin"), (PT(game, it), Made(game)));
        Pay(game, it, "{3}{R}{T}");
        As(game, "Shock", "{R}");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("18:16", Lives(game));
        var (mine, foe) = (Mine(game), Foe(game, 2, 5));
        Hit(game, mine, foe, 3);
        Assert.Equal((Zone.Battlefield, 3), (In(game, foe), game.State.Object(foe).Damage));
        Fight(game, [mine]);
        Assert.Equal("18:12", Lives(game));
        Turn(game, P1);
        As(game, "Shock", "{R}");
        Assert.Equal("18:10", Lives(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Whippoorwill_dooms_a_creature_past_regeneration_and_prevention(bool doomed)
    {
        var game = Start(new Do("Uthden Troll"), new Do("Uthden Troll", says: "prevent"));
        var it = Play(game, "Whippoorwill", "{G}");
        var troll = Put(game, "Uthden Troll", P1);
        Assert.Equal("1/1", PT(game, it));
        if (doomed) Pay(game, it, "{G}{G}{T}");
        Use(game, troll, "Regenerate", P1);
        As(game, "Shock", "{R}");
        Assert.Equal(doomed ? Zone.Exile : Zone.Battlefield, In(game, troll));
        troll = Put(game, "Uthden Troll", P1);
        game.Emit(new Untapped(it));
        if (doomed) Pay(game, it, "{G}{G}{T}");
        As(game, "Healing Salve", "{W}", by: P1);
        As(game, "Shock", "{R}");
        Assert.Equal(doomed ? Zone.Exile : Zone.Battlefield, In(game, troll));
    }

    [Fact]
    public void Whippoorwill_lets_go_when_the_turn_ends()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Whippoorwill");
        var foe = Foe(game);
        Pay(game, it, "{G}{G}{T}");
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(true, 18, "Graveyard", "Ox,Plains")]
    [InlineData(false, 20, "Library", "Ox,Plains,Shock")]
    public void Chaos_Wand_casts_their_next_instant_or_sorcery_for_nothing(bool cast, int life, string zone, string bottom)
    {
        var game = Start(new Do("P1", yes: cast));
        var it = Play(game, "Chaos Wand", "{3}");
        Only(game, "Under:1", P1);
        var shock = Top(game, "Shock", P1);
        Deck(game, "Ox:3 Plains", P1);
        Pay(game, it, "{4}{T}");
        Assert.Equal((life, zone, bottom, "Under", "", ""), (Life(game, P1), Zones(game, shock), Bottoms(game, cast ? 2 : 3, P1), Topmost(game, P1), HandOf(game), ExileOf(game, P1)));
    }

    [Fact]
    public void Chaos_Wand_without_an_instant_or_sorcery_puts_the_whole_library_back()
    {
        var game = Start();
        var it = Put(game, "Chaos Wand");
        Only(game, "Ox:3 Plains Elk:2", P1);
        Pay(game, it, "{4}{T}");
        Assert.Equal((3, ""), (Library(game, P1), ExileOf(game, P1)));
    }

    [Theory]
    [InlineData("untapped")]
    [InlineData("taken")]
    [InlineData("gone")]
    public void Coffin_Queen_holds_a_dead_creature_while_she_stays_tapped_and_yours(string how)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Coffin Queen", "{2}{B}");
        var dead = Grave(game, Body("Dead"), P1);
        Grave(game, Trick(), P1);
        Grave(game, Body("Own"));
        Pay(game, it, "{2}{B}{T}");
        Assert.Equal((Zone.Battlefield, P0, "Dead,Own"), (In(game, dead), Whose(game, dead), Offer(game)));
        Turn(game, P1, Step.Untap);
        Say(game, "Untap Coffin Queen", "no");
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, Zone.Battlefield), (Tapped(game, it), In(game, dead)));
        if (how == "untapped")
        {
            Say(game, "Untap Coffin Queen", "yes");
            Turn(game, P0, Step.Untap, Step.Upkeep);
            Assert.False(Tapped(game, it));
        }
        else if (how == "taken") game.Emit(new ControlChanged(it, P1));
        else Dies(game, it);
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Stardew_Valley_makes_mana_and_Food()
    {
        var game = Start();
        var it = PlayLand(game, "Stardew Valley");
        Assert.Equal("C", TapsFor(game, it));
        Foe(game);
        Assert.False(Offered(game, it, "{2}", "food"));
        var mine = Mine(game);
        Pay(game, it, "{2}{T}", "food");
        Assert.Equal(("Colorless Artifact Food", true), (Made(game), Tapped(game, mine)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stardew_Valley_draws_a_card_and_lets_the_opponent_have_a_permanent(bool taken)
    {
        var game = Start(new Do("Mine", yes: false), new Do(yes: taken));
        var it = Put(game, "Stardew Valley");
        var mine = Mine(game);
        Foe(game);
        OnlyAsASorcery(game, it, "{3}", "draw a card");
        Pay(game, it, "{3}{T}", "draw a card");
        Assert.Equal((1, taken ? P1 : P0, "Mine,Stardew Valley"), (Hand(game), Whose(game, mine), Offer(game)));
        Turn(game, P1);
        Assert.Equal(taken ? P1 : P0, Whose(game, mine));
    }

    [Theory]
    [InlineData("discards", "Trick", "", "19:19", "2/2 1")]
    [InlineData("top", "", "Trick", "20:20", "2/2 0")]
    [InlineData("empty", "", "", "20:20", "2/2 0")]
    public void Tainted_Specter_hurts_everyone_when_the_player_discards(string way, string grave, string top, string lives, string damage)
    {
        var game = Start(new Do("P1"), new Do(yes: way == "top"));
        var it = Play(game, "Tainted Specter", "{3}{B}");
        Assert.True(Has(game, it, "Flying"));
        var (mine, small) = (Mine(game), Foe(game, 1, 1));
        if (way != "empty") Held(game, Trick(), P1);
        OnlyAsASorcery(game, it, "{1}{B}{B}");
        Pay(game, it, "{1}{B}{B}{T}");
        Assert.Equal((grave, lives, damage, damage), (GraveOf(game, P1).Replace("Foe,", ""), Lives(game), $"{PT(game, mine)} {game.State.Object(mine).Damage}", $"{PT(game, it)} {game.State.Object(it).Damage}"));
        Assert.Equal((way == "discards" ? Zone.Graveyard : Zone.Battlefield, 0, way == "top"), (In(game, small), Hand(game, P1), top != "" && Topmost(game, P1) == top));
    }

    [Theory]
    [InlineData("{U}", "{R}", "U", "R")]
    [InlineData("{1}", "{G}", "C", "G")]
    public void Jeweled_Amulet_keeps_the_type_of_the_mana_it_was_charged_with_last(string first, string second, string made, string then)
    {
        var game = Start();
        var it = Play(game, "Jeweled Amulet", "");
        string Discharge()
        {
            game.Emit(new Untapped(it));
            game.Emit(new PoolEmptied(P0));
            Assert.False(Offered(game, it, "{1}", "put a charge"));
            Pay(game, it, "{T}", "remove a charge", left: 1);
            Assert.Equal(0, Counters(game, it, "charge"));
            game.Emit(new Untapped(it));
            var pool = game.P0().Pool;
            return string.Concat(Colors.All.Where(x => pool.Colored.GetValueOrDefault(x) > 0).Select(ManaCost.Symbol)) is { Length: > 0 } color ? color : "C";
        }
        Assert.False(Offered(game, it, "", "remove a charge"));
        Pay(game, it, first + "{T}", "put a charge", x: true);
        Assert.Equal(1, Counters(game, it, "charge"));
        Assert.Equal(made, Discharge());
        Pay(game, it, second + "{T}", "put a charge", x: true);
        Assert.Equal(then, Discharge());
    }

    [Fact]
    public void Assault_Formation_fights_with_toughness_and_sends_a_Defender_out()
    {
        var game = Start(new Do("Wall"));
        var it = Play(game, "Assault Formation", "{1}{G}");
        var (wall, other, foe) = (Mine(game, 0, 4, "Wall", keywords: "Defender"), Mine(game, 0, 3, "Other", keywords: "Defender"), Foe(game, 3, 4));
        Pay(game, it, "{G}", "can attack");
        Assert.Equal("Wall", Declare(game, wall, other));
        Blocks(game);
        Strike(game);
        Assert.Equal("20:16", Lives(game));
        Pay(game, it, "{2}{G}", "+0/+1");
        Assert.Equal(("0/5", "0/4", "3/4"), (PT(game, wall), PT(game, other), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("0/4", PT(game, wall));
        Declare(game, foe);
        Blocks(game);
        Strike(game);
        Assert.Equal("17:16", Lives(game));
        Turn(game, P0);
        Assert.Equal("", Declare(game, wall));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("Sword of Kaldra", "Shield of Kaldra")]
    [InlineData("Sword of Kaldra|Shield of Kaldra", "")]
    public void Helm_of_Kaldra_calls_the_avatar_when_you_have_all_three(string mine, string theirs)
    {
        var game = Start();
        var it = Play(game, "Helm of Kaldra", "{3}");
        foreach (var name in mine.Split('|').Where(x => x != "")) Put(game, name);
        foreach (var name in theirs.Split('|').Where(x => x != "")) Put(game, name, P1);
        Pay(game, it, "{1}", "create Kaldra");
        if (!mine.Contains('|'))
        {
            Assert.Empty(Tokens(game));
            return;
        }
        var kaldra = Assert.Single(Tokens(game));
        Assert.Equal(("Kaldra", "9/9 Colorless Creature Avatar", "True,True,True,True", true), (kaldra.Card.Name, Looks(game, kaldra.Id), string.Join(",", new[] { "FirstStrike", "Trample", "Haste", "Indestructible" }.Select(x => Has(game, kaldra.Id, x))), Now(game, kaldra.Id).Supertypes.Contains("Legendary")));
        Assert.Equal(3, game.State.Battlefield.Count(x => x.AttachedTo == kaldra.Id));
    }

    [Fact]
    public void Helm_of_Kaldra_equips_for_two()
    {
        var game = Start(new Do("Mine"));
        var it = Put(game, "Helm of Kaldra");
        var mine = Mine(game);
        Pay(game, it, "{2}", "equip {");
        Assert.Equal("True,True,True", string.Join(",", new[] { "FirstStrike", "Trample", "Haste" }.Select(x => Has(game, mine, x))));
    }

    [Fact]
    public void Plague_Nurse_makes_your_other_toxic_creatures_more_toxic_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Plague Nurse", "{3}{G}");
        int Poisoned(ObjectId by)
        {
            var before = game.P1().Poison;
            Hit(game, by, P1, 1);
            return game.P1().Poison - before;
        }
        var (toxic, plain) = (Put(game, "Pestilent Syphoner"), Mine(game));
        var theirs = Put(game, "Pestilent Syphoner", P1);
        Assert.Equal(("3/4", 2, 1, 0), (PT(game, it), Poisoned(it), Poisoned(toxic), Poisoned(plain)));
        Pay(game, it, "{2}{G}");
        Assert.False(Offered(game, it, "{2}{G}"));
        Assert.Equal((2, 2, 0), (Poisoned(it), Poisoned(toxic), Poisoned(plain)));
        Hit(game, theirs, P0, 1);
        Assert.Equal(1, game.P0().Poison);
        Turn(game, P1);
        Assert.Equal((1, true), (Poisoned(toxic), Offered(game, it, "{2}{G}")));
    }

    [Fact]
    public void Knight_of_Valor_weakens_the_blockers_without_flanking_once_a_turn()
    {
        var game = Start();
        var it = Play(game, "Knight of Valor", "{2}{W}");
        var mine = Mine(game);
        var (foe, flanker, other) = (Foe(game, 4, 4), Foe(game, 4, 4, "Flanker", keywords: "Flanking"), Foe(game, 4, 4, "Other"));
        Declare(game, it, mine);
        Blocks(game, (foe, it), (flanker, it), (other, mine));
        Assert.Equal(("3/3", "4/4", "4/4"), (PT(game, foe), PT(game, flanker), PT(game, other)));
        Pay(game, it, "{1}{W}");
        Assert.Equal(("2/2", "4/4", "4/4", "2/2", false), (PT(game, foe), PT(game, flanker), PT(game, other), PT(game, it), Offered(game, it, "{1}{W}")));
        Turn(game, P1);
        Assert.Equal(("4/4", true), (PT(game, foe), Offered(game, it, "{1}{W}")));
    }

    [Fact]
    public void Mangaras_Tome_hides_five_cards_and_draws_from_them_instead()
    {
        var game = Start(new Do("Ox"));
        Only(game, "Rune:1:Sorcery Ox:1 Ox:1 Ox:1 Rune:1:Sorcery Ox:1 Ox:1 Rune:1:Sorcery");
        var it = Play(game, "Mangara's Tome", "{5}");
        Assert.Equal(("Ox,Ox,Ox,Ox,Ox", 3, true), (ExileOf(game), Library(game), Shuffled(game)));
        Assert.All(game.P0().Exile, x => Assert.Equal((true, false), (game.State.Object(x).FaceDown, game.State.Object(x).IsKnownTo(P1))));
        Pay(game, it, "{2}");
        Draws(game, 2);
        Assert.Equal(("Ox,Rune", 4, 2), (HandOf(game), game.P0().Exile.Count, Library(game)));
        Pay(game, it, "{2}");
        Pay(game, it, "{2}");
        Draws(game, 1, P1);
        Draws(game, 2);
        Assert.Equal(("Ox,Ox,Ox,Rune", 2, 2), (HandOf(game), game.P0().Exile.Count, Library(game)));
        Pay(game, it, "{2}");
        Turn(game, P1);
        Draws(game, 1);
        Assert.Equal((2, 1), (game.P0().Exile.Count, Library(game)));
    }

    [Fact]
    public void Mangaras_Tome_gives_the_top_card_of_a_shuffled_pile_not_one_chosen()
    {
        var game = Start();
        var firsts = new HashSet<string>();
        for (var i = 0; i < 12; i++)
        {
            Only(game, "A:1 B:1 C:1 D:1 E:1");
            var it = Put(game, "Mangara's Tome");
            Settle(game);
            Pay(game, it, "{2}");
            var asked = Of(game).Asked.Count(x => x is ChooseTargets);
            Draws(game, 1);
            Assert.Equal(asked, Of(game).Asked.Count(x => x is ChooseTargets));
            firsts.Add(HandOf(game));
            foreach (var id in game.P0().Hand.Concat(game.P0().Exile).Append(it)) game.MoveToZone(id, Zone.Graveyard);
        }
        Assert.InRange(firsts.Count, 3, 5);
    }

    [Fact]
    public void Mangaras_Tome_with_an_empty_pile_replaces_the_draw_with_nothing()
    {
        var game = Start();
        var it = Enter(game, "Mangara's Tome");
        foreach (var id in game.P0().Exile) game.MoveToZone(id, Zone.Graveyard);
        Pay(game, it, "{2}");
        Draws(game, 1);
        Assert.Equal((0, 35), (Hand(game), Library(game)));
    }

    [Theory]
    [InlineData(true, "Graveyard", "23:20")]
    [InlineData(false, "Battlefield", "20:20")]
    public void Bronzebeak_Foragers_hold_a_permanent_and_may_bury_it_for_life(bool buried, string zone, string lives)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{2}{G}");
        Put(game, "Plains", P1);
        Stone(game, P1);
        var it = Play(game, "Bronzebeak Foragers", "{3}{W}");
        Assert.Equal(("3/4", Zone.Exile, "Foe,Stone"), (PT(game, it), In(game, foe), Offer(game)));
        game.MoveToZone(Put(game, Body("Elsewhere", cost: "{2}{G}"), P1), Zone.Exile);
        Assert.False(Offered(game, it, "{1}{W}") && buried);
        if (buried)
        {
            Say(game, "Choose X", "3");
            Pay(game, it, "{3}{W}", x: true);
            Assert.Equal(("Foe", "Foe", lives), (Offer(game), GraveOf(game, P1), Lives(game)));
        }
        Dies(game, it);
        Assert.Equal((zone, lives), (Zones(game, foe), Lives(game)));
    }

    [Theory]
    [InlineData("Forest", true)]
    [InlineData("Ox:2", false)]
    public void Cruel_Deceiver_looks_and_becomes_deadly_when_a_land_is_revealed(string top, bool deadly)
    {
        var game = Start();
        var it = Play(game, "Cruel Deceiver", "{1}{B}");
        var card = Deck(game, top)[0];
        Pay(game, it, "{1}", "look");
        Assert.Equal((true, false), (game.State.Object(card).IsKnownTo(P0), game.State.Object(card).IsKnownTo(P1)));
        Pay(game, it, "{2}", "reveal");
        Assert.Equal((Zone.Library, false, true), (In(game, card), Offered(game, it, "{2}", "reveal"), game.Log.OfType<Revealed>().Any(x => x.Objects.Contains(card))));
        var (foe, next) = (Foe(game, 1, 9), Foe(game, 1, 9, "Next"));
        Hit(game, it, foe, 1);
        Assert.Equal(deadly ? Zone.Graveyard : Zone.Battlefield, In(game, foe));
        Turn(game, P1);
        Hit(game, it, next, 1);
        Assert.Equal((Zone.Battlefield, true), (In(game, next), Offered(game, it, "{2}", "reveal")));
    }

    [Fact]
    public void Feral_Appetite_makes_Pests_of_dead_creatures_and_sharpens_them_as_they_attack()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Feral Appetite", "{2}{G}");
        var (dead, trick) = (Grave(game, Body("Dead"), P1), Grave(game, Trick()));
        Pay(game, it, "{1}{G}");
        Assert.Equal(("Exile,Graveyard", "1/1 Black Green Creature Pest"), (Zones(game, dead, trick), Made(game)));
        Say(game, "", "Trick");
        Pay(game, it, "{1}{G}");
        var pest = Assert.Single(Tokens(game)).Id;
        Assert.Equal((Zone.Exile, false), (In(game, trick), Has(game, pest, "Deathtouch")));
        var bear = Mine(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, pest, bear);
        Assert.Equal(("2/1", true, "2/2", false), (PT(game, pest), Has(game, pest, "Deathtouch"), PT(game, bear), Has(game, bear, "Deathtouch")));
        game.Emit(new CombatEnded());
        Assert.Equal("1/1", PT(game, pest));
        Dies(game, pest);
        Assert.Equal("21:20", Lives(game));
    }

    [Theory]
    [InlineData("Dead|Gone", "Exile,Exile,Graveyard,Graveyard", 22)]
    [InlineData("Dead|Trick", "Exile,Graveyard,Exile,Graveyard", 21)]
    [InlineData("", "Graveyard,Graveyard,Graveyard,Graveyard", 20)]
    public void Tymaret_Chosen_from_Death_is_as_tough_as_your_devotion_and_gains_life_for_creature_cards(string picks, string zones, int life)
    {
        var game = Start();
        var it = Play(game, "Tymaret, Chosen from Death", "{B}{B}");
        Assert.Equal("2/2", PT(game, it));
        Charm(game, cost: "{1}{B}{B}");
        Charm(game, P1, cost: "{B}");
        Assert.Equal("2/4", PT(game, it));
        ObjectId[] cards = [Grave(game, Body("Dead")), Grave(game, Body("Gone"), P1), Grave(game, Trick()), Grave(game, Body("Left"))];
        Say(game, "", picks);
        Pay(game, it, "{1}{B}");
        Assert.Equal((zones, life), (Zones(game, cards), Life(game)));
    }

    [Fact]
    public void Stay_Hidden_Stay_Silent_taps_a_creature_for_good_and_shuffles_it_away_for_a_manifested_card()
    {
        var game = Start(new Do("Foe|Dread"));
        var foe = Foe(game);
        var it = Play(game, "Stay Hidden, Stay Silent", "{1}{U}");
        Assert.Equal((foe, true), (game.State.Object(it).AttachedTo, Tapped(game, foe)));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P0);
        var cards = Deck(game, "Dread:3 Rune:1:Sorcery Rest:1");
        OnlyAsASorcery(game, it, "{4}{U}{U}");
        Pay(game, it, "{4}{U}{U}");
        Assert.Equal((Zone.Library, Zone.Graveyard, true, false), (In(game, foe), In(game, it), Shuffled(game, P1), Shuffled(game)));
        Assert.Equal(("Battlefield,Graveyard,Library", true, "2/2 Colorless Creature", P0), (Zones(game, cards), game.State.Object(cards[0]).FaceDown, Looks(game, cards[0]), Whose(game, cards[0])));
    }

    [Fact]
    public void Biomancers_Familiar_makes_abilities_of_your_creatures_cheaper_and_a_creature_adapt_once_more()
    {
        var game = Start(new Do("Incubation Druid"));
        var druid = Put(game, "Incubation Druid");
        var theirs = Put(game, "Incubation Druid", P1);
        Assert.False(Offered(game, druid, "{2}{G}{G}", "adapt"));
        var it = Play(game, "Biomancer's Familiar", "{G}{U}");
        Pay(game, druid, "{1}{G}{G}", "adapt");
        Assert.Equal(3, Counters(game, druid));
        Assert.False(Offered(game, theirs, "{2}{G}{G}", "adapt", P1));
        Assert.False(Offered(game, Put(game, "Cruel Deceiver"), ""));
        Assert.True(Offered(game, Put(game, "Cruel Deceiver"), "{1}", "reveal"));
        Pay(game, druid, "{1}{G}{G}", "adapt");
        Assert.Equal(3, Counters(game, druid));
        Pay(game, it, "{T}");
        Pay(game, druid, "{1}{G}{G}", "adapt");
        Assert.Equal(6, Counters(game, druid));
        Pay(game, druid, "{1}{G}{G}", "adapt");
        Assert.Equal(6, Counters(game, druid));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Turn(game, P1);
        Pay(game, druid, "{1}{G}{G}", "adapt");
        Assert.Equal(6, Counters(game, druid));
    }

    [Theory]
    [InlineData(false, "Graveyard", "Battlefield")]
    [InlineData(true, "Battlefield", "Exile")]
    public void Goblin_Welder_swaps_an_artifact_for_one_in_its_controllers_graveyard(bool gone, string first, string second)
    {
        var game = Start(new Do("Stone|Gem"));
        var it = Play(game, "Goblin Welder", "{R}");
        Put(game, Thing("My Stone", "{1}", "Artifact"), P0);
        var (stone, gem) = (Stone(game, P1), Grave(game, Golem("Gem"), P1));
        Grave(game, Body("Dead"), P1);
        Pay(game, it, "{T}", settle: false);
        Assert.Equal((Zone.Battlefield, "Gem"), (In(game, stone), Offer(game)));
        if (gone) game.MoveToZone(gem, Zone.Exile);
        Settle(game);
        Assert.Equal((first, second, P1), (Zones(game, stone), Zones(game, gem), Whose(game, gem)));
        Assert.Equal(!gone, game.Log.OfType<Sacrificed>().Any(x => x.Object == stone && x.Player == P1));
    }

    [Fact]
    public void Seasinger_charms_a_creature_of_an_Island_player_while_she_stays_tapped()
    {
        var game = Start(new Do("Foe"));
        Lands(game, "Island");
        var it = Play(game, "Seasinger", "{1}{U}{U}");
        Assert.Equal((Zone.Battlefield, "0/1"), (In(game, it), PT(game, it)));
        var foe = Foe(game);
        Assert.False(Offered(game, it) && Offer(game)?.Contains("Foe") == true);
        var island = Lands(game, "Island", P1)[0];
        Pay(game, it, "{T}");
        Assert.Equal(P0, Whose(game, foe));
        game.MoveToZone(island, Zone.Graveyard);
        Turn(game, P1, Step.Untap);
        Say(game, "Untap Seasinger", "no");
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, P0), (Tapped(game, it), Whose(game, foe)));
        Say(game, "Untap Seasinger", "yes");
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, P1), (Tapped(game, it), Whose(game, foe)));
    }

    [Fact]
    public void Seasinger_goes_without_an_Island_of_yours_and_targets_only_where_an_Island_is()
    {
        var game = Start(new Do("Foe"));
        Lands(game, "Island", P1);
        Lands(game, "Forest");
        var it = Enter(game, "Seasinger");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Lands(game, "Island");
        var next = Enter(game, "Seasinger");
        game.MoveToZone(game.State.Battlefield.First(x => x.Card.Name == "Island" && x.Controller == P1).Id, Zone.Graveyard);
        var foe = Foe(game);
        Say(game, "", "Foe");
        if (Abilities(game, next).Count > 0) Pay(game, next, "{T}", x: true);
        Assert.Equal((Zone.Battlefield, P1), (In(game, next), Whose(game, foe)));
    }

    [Theory]
    [InlineData("P0", true)]
    [InlineData("P1", true)]
    [InlineData("P1", false)]
    public void Obeka_Brute_Chronologist_lets_the_player_whose_turn_it_is_end_it(string whose, bool ends)
    {
        var active = whose == "P0" ? P0 : P1;
        var game = Start(new Do(yes: active == P0 && ends), new Do(yes: active == P1 && ends));
        var it = Play(game, "Obeka, Brute Chronologist", "{1}{U}{B}{R}");
        Assert.Equal("3/4", PT(game, it));
        foreach (var _ in Enumerable.Range(0, 9)) Held(game, Trick("{9}"), active);
        var hurt = Mine(game, 2, 5);
        var spell = Held(game, Trick("{0}", "Instant", "Spell"));
        Of(game).Acts.Enqueue((state, x) => state.Step == Step.Upkeep && x is CastSpell cast && cast.Card == spell);
        Of(game).Acts.Enqueue((state, x) => x is ActivateAbility use && use.Source == it);
        game.Emit(new DamageDealt(null, TargetRef.Of(hurt), 3, false));
        var before = game.Log.Count;
        game.PlayTurn(active);
        var steps = game.Log.Skip(before).OfType<StepBegan>().Select(x => x.Step).ToList();
        Assert.Empty(Of(game).Acts);
        Assert.Equal((!ends, ends ? Zone.Exile : Zone.Graveyard, 7), (steps.Contains(Step.Draw), In(game, spell), Hand(game, active)));
        Assert.Equal((Step.Cleanup, 0), (steps[^1], game.State.Object(hurt).Damage));
    }

    [Fact]
    public void Lady_Octopus_Inspired_Inventor_grows_ingenious_with_two_draws_a_turn_and_builds_for_nothing()
    {
        var game = Start(new Do("Gadget"));
        var it = Play(game, "Lady Octopus, Inspired Inventor", "{U}");
        Assert.Equal("0/2", PT(game, it));
        Draws(game, 1);
        Assert.Equal(1, Counters(game, it, "ingenuity"));
        Draws(game, 1, P1);
        Draws(game, 2);
        Assert.Equal(2, Counters(game, it, "ingenuity"));
        Turn(game, P1);
        Draws(game, 1);
        Assert.Equal(3, Counters(game, it, "ingenuity"));
        ObjectId[] held = [Held(game, Thing("Gadget", "{3}", "Artifact")), Held(game, Thing("Dear", "{4}", "Artifact")), Held(game, Trick("{1}", "Instant")), Grave(game, Thing("Old", "{1}", "Artifact"))];
        Pay(game, it, "{T}");
        Assert.Equal("Battlefield,Hand,Hand,Graveyard", Zones(game, held));
        Assert.DoesNotContain("Dear", Offer(game) ?? "");
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 0, 2)]
    public void Solar_Array_gives_the_next_artifact_spell_sunburst(bool creature, int power, int charge)
    {
        var game = Start(new Do(says: "Green"));
        var it = Play(game, "Solar Array", "{3}");
        Pay(game, it, "{T}", left: 1);
        Assert.Equal((1, 0), (game.P0().Pool.Colored.GetValueOrDefault(Color.Green), game.State.Stack.Count));
        var trick = As(game, Trick(), "{1}");
        var first = As(game, creature ? Golem(cost: "{3}") : Thing("Orb", "{3}", "Artifact"), "{U}{U}{R}");
        var second = As(game, Golem(cost: "{2}"), "{U}{R}");
        Assert.Equal((power, charge, 0, Zone.Graveyard), (Counters(game, first), Counters(game, first, "charge"), Counters(game, second), In(game, trick)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", left: 1);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(0, Counters(game, As(game, Golem(cost: "{2}"), "{U}{R}")));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 3)]
    public void Incubation_Druid_makes_mana_of_the_types_your_lands_could(int counters, int made)
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Incubation Druid", "{1}{G}");
        Assert.Equal("0/2", PT(game, it));
        Assert.Equal("", TapsFor(game, it));
        Lands(game, "Mountain", P1);
        Assert.Equal("", TapsFor(game, it));
        Lands(game, "Forest Island Desert");
        Grown(game, it, counters);
        Assert.Equal("CGU", TapsFor(game, it));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == it && x.Color == Color.Blue), P0);
        Assert.Equal((made, made), (game.P0().Pool.Total, game.P0().Pool.Colored.GetValueOrDefault(Color.Blue)));
    }

    [Theory]
    [InlineData("Two", "20:17", "Two,Foe")]
    [InlineData("Mine", "20:18", "Mine,Foe")]
    public void Balduvian_Warlord_has_a_blocker_block_another_attacker(string now, string lives, string dead)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Balduvian Warlord", "{3}{R}");
        Assert.Equal("3/2", PT(game, it));
        var (mine, two, foe) = (Mine(game, 3, 3), Mine(game, 2, 2, "Two"), Foe(game, 3, 2));
        Assert.False(Offered(game, it));
        Declare(game, mine, two);
        Assert.False(Offered(game, it));
        Blocks(game, (foe, mine));
        Say(game, "", now);
        Say(game, "target", "Foe");
        Pay(game, it, "{T}");
        Assert.Equal(now == "Two" ? two : mine, game.State.Object(foe).Blocking);
        Strike(game);
        Assert.Equal((lives, dead), (Lives(game), (now == "Two" ? In(game, two) : In(game, mine)) == Zone.Graveyard && In(game, foe) == Zone.Graveyard ? dead : Zones(game, mine, two, foe)));
    }

    [Fact]
    public void Balduvian_Warlord_leaves_an_attacker_blocked_that_another_blocked_too()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Balduvian Warlord");
        var (mine, two, foe, second) = (Mine(game, 3, 9), Mine(game, 2, 9, "Two"), Foe(game, 1, 9), Foe(game, 1, 9, "Second"));
        Declare(game, mine, two);
        Blocks(game, (foe, mine), (second, mine));
        game.MoveToZone(second, Zone.Hand);
        Say(game, "", "Two");
        Say(game, "target", "Foe");
        Pay(game, it, "{T}");
        Strike(game);
        Assert.Equal(("20:20", 0, 1, 2), (Lives(game), game.State.Object(mine).Damage, game.State.Object(two).Damage, game.State.Object(foe).Damage));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Conduit_of_Worlds_casts_a_dead_permanent_as_the_only_spell_of_the_turn(bool castBefore)
    {
        var game = Start(new Do("Dead"));
        var it = Put(game, "Conduit of Worlds");
        var (dead, land) = (Grave(game, Body("Dead", cost: "{1}{G}")), Grave(game, "Forest"));
        Grave(game, Trick());
        Assert.False(For(game, dead, "{1}{G}"));
        LandFrom(game, land);
        Assert.Equal(Zone.Battlefield, In(game, land));
        var more = Held(game, Trick("{1}", "Instant", "More"));
        if (castBefore) As(game, Trick("{1}", "Instant"), "{1}");
        Put(game, "Forest");
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((castBefore ? Zone.Graveyard : Zone.Battlefield, castBefore, "Dead"), (In(game, dead), For(game, more, "{1}"), Offer(game)));
        Assert.Equal(castBefore ? 0 : 2, game.State.Battlefield.Count(x => x.Tapped && Is(game, x.Id, "Land")));
        Turn(game, P1);
        Assert.True(For(game, more, "{1}"));
    }

    [Fact]
    public void Conduit_of_Worlds_cast_this_turn_is_the_spell_of_the_turn_itself()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Conduit of Worlds", "{2}{G}{G}");
        var dead = Grave(game, Body("Dead", cost: "{0}"));
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData(2, "2/2 Black Creature Aetherborn", 0)]
    [InlineData(1, "1/1 Black Creature Aetherborn", 1)]
    [InlineData(0, "", 2)]
    public void Aether_Refinery_doubles_energy_and_turns_it_into_an_Aetherborn(int paid, string made, int left)
    {
        var game = Start(new Do(number: paid, yes: paid > 0));
        var it = Play(game, "Aether Refinery", "{4}{R}{R}");
        Pay(game, it, "{T}");
        Assert.Equal((made, left), (Made(game), game.P0().Energy));
    }

    [Fact]
    public void Aether_Refinery_doubles_what_other_cards_give_you_alone()
    {
        var game = Start();
        Put(game, "Aether Refinery");
        Put(game, "Aether Refinery");
        Enter(game, "Primal Prayers");
        Enter(game, "Primal Prayers", P1);
        Assert.Equal((8, 2), (game.P0().Energy, game.P1().Energy));
    }

    [Fact]
    public void Maddening_Imp_drives_their_creatures_to_attack_and_destroys_those_that_did_not()
    {
        var game = Start();
        var it = Play(game, "Maddening Imp", "{2}{B}");
        Assert.Equal(("1/1", true, false), (PT(game, it), Has(game, it, "Flying"), Offered(game, it)));
        ObjectId[] theirs = [Foe(game), Foe(game, name: "Tired"), Foe(game, 0, 4, "Wall", "Wall")];
        var mine = Mine(game);
        Turn(game, P1);
        Tire(game, theirs[1]);
        Pay(game, it, "{T}");
        var late = Foe(game, name: "Late");
        Combat(game, Step.BeginCombat, []);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Combat(game, Step.DeclareAttackers, []);
        Assert.Equal("Foe,Late", Attacking(game));
        Blocks(game);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal("Battlefield,Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, [.. theirs, late, mine]));
    }

    [Theory]
    [InlineData("Mine", true, "19:20", 1, 0)]
    [InlineData("Foe", true, "20:19", 0, 1)]
    [InlineData("Foe", false, "20:20", 0, 0)]
    public void Requiem_Monolith_gives_cards_for_the_creatures_wounds(string target, bool hurt, string lives, int mine, int theirs)
    {
        var game = Start(new Do(target, yes: target == "Mine"), new Do(yes: hurt));
        var it = Play(game, "Requiem Monolith", "{2}{B}");
        var (own, foe) = (Mine(game, 2, 9), Foe(game, 2, 9));
        OnlyAsASorcery(game, it, "");
        Pay(game, it, "{T}");
        Assert.Equal((lives, mine, theirs), (Lives(game), Hand(game), Hand(game, P1)));
        var on = target == "Mine" ? own : foe;
        Hit(game, own, on, 3);
        Assert.Equal((target == "Mine" ? mine + 3 : mine, target == "Foe" ? theirs + 3 : theirs, 34 + (20 - 3) - 34 + 3 - mine - theirs - 3), (Hand(game), Hand(game, P1), target == "Mine" ? Life(game) : Life(game, P1)));
        Turn(game, P1);
        Hit(game, own, on, 1);
        Assert.Equal(mine + theirs + 3, Hand(game) + Hand(game, P1));
    }

    [Theory]
    [InlineData("Mine", true)]
    [InlineData("P0", true)]
    [InlineData("Foe", false)]
    public void Emissary_of_Grudges_turns_a_spell_against_you_around_once(string target, bool offered)
    {
        var game = Start(new Do("Shock|P1"), new Do(target));
        var it = Play(game, "Emissary of Grudges", "{5}{R}");
        Assert.Equal(("6/5", true, true), (PT(game, it), Has(game, it, "Flying"), Has(game, it, "Haste")));
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.False(Offered(game, it));
        As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.Equal(offered, Offered(game, it));
        if (!offered) return;
        Pay(game, it, "");
        Assert.Equal((Zone.Battlefield, Zone.Battlefield, "20:18"), (In(game, mine), In(game, foe), Lives(game)));
        As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Settle(game);
        As(game, "Shock", "{R}", by: P1, settle: false);
        Assert.False(Offered(game, it));
    }

    [Fact]
    public void Emissary_of_Grudges_turns_an_ability_around_and_leaves_your_own_spells_alone()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Enter(game, "Emissary of Grudges");
        var (mine, foe) = (Mine(game), Foe(game));
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        var own = As(game, "Shock", "{R}", settle: false);
        Assert.False(Offered(game, it));
        game.MoveToZone(own, Zone.Hand);
        game.Emit(new PriorityGiven(P1));
        game.Take(Abilities(game, pinger, P1).First(), P1);
        Say(game, "", "Prodigal Sorcerer");
        Pay(game, it, "");
        Assert.Equal("Battlefield,Battlefield,Graveyard", Zones(game, mine, foe, pinger));
    }

    [Theory]
    [InlineData("P1", "18:16")]
    [InlineData("P0", "12:18")]
    public void Suffocation_strikes_the_caster_of_the_last_red_spell_that_hurt_you(string last, string lives)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        var it = Held(game, "Suffocation");
        Assert.False(For(game, it, "{1}{U}"));
        Hit(game, Foe(game, cost: "{R}"), P0, 1, false);
        game.Emit(new LifeChanged(P0, 1, "test"));
        Assert.False(For(game, it, "{1}{U}"));
        As(game, "Shock", "{R}", by: P1);
        if (last == "P0")
        {
            As(game, "Shock", "{R}");
            game.Emit(new LifeChanged(P1, -2, "test"));
        }
        Assert.Equal(last == "P0" ? "16:18" : "18:20", Lives(game));
        Play(game, "Suffocation", "{1}{U}");
        Assert.Equal((lives, 1), (Lives(game), Hand(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Hand(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, false), (Hand(game), For(game, it, "{1}{U}")));
    }

    [Fact]
    public void Withering_Wisps_burn_as_often_as_you_have_snow_Swamps_and_go_when_no_creature_is_left()
    {
        var game = Start();
        var it = Play(game, "Withering Wisps", "{1}{B}{B}");
        var foe = Foe(game, 2, 3);
        Lands(game, "Swamp Snow-Covered_Forest".Replace("Snow-Covered_Forest", "Mountain"));
        Assert.False(Offered(game, it, "{B}"));
        Tire(game, Put(game, "Snow-Covered Swamp"), Put(game, "Snow-Covered Swamp"), Put(game, "Snow-Covered Forest"), Put(game, "Snow-Covered Swamp", P1));
        Pay(game, it, "{B}");
        Pay(game, it, "{B}");
        Assert.Equal(("18:18", 2, false), (Lives(game), game.State.Object(foe).Damage, Offered(game, it, "{B}")));
        Go(game, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P1);
        Assert.True(Offered(game, it, "{B}"));
        Dies(game, foe);
        Go(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Stone|Foe", "Graveyard,Graveyard,Battlefield,Battlefield", "Big")]
    [InlineData("Stone|Foe|Charm", "Graveyard,Graveyard,Graveyard,Battlefield", "Big,Small,Two")]
    [InlineData("", "Battlefield,Battlefield,Battlefield,Battlefield", "")]
    public void Urgent_Necropsy_collects_evidence_for_what_it_destroys(string targets, string zones, string evidence)
    {
        var game = Start();
        ObjectId[] all = [Stone(game, P1), Foe(game), Charm(game, P1), Walker(game, "Jace Beleren", 3, P1)];
        foreach (var (name, cost) in new[] { ("Big", "{4}"), ("Small", "{1}"), ("Two", "{1}") }) Grave(game, Trick(cost, name: name));
        Say(game, "Choose a target", targets);
        Say(game, "evidence", evidence.Replace(',', '|'));
        var it = Way(game, "Urgent Necropsy", "{2}{B}{G}", null);
        Assert.Equal((zones, evidence, Zone.Graveyard), (Zones(game, all), ExileOf(game), In(game, it)));
    }

    [Fact]
    public void Urgent_Necropsy_cannot_take_more_than_the_evidence_there_is()
    {
        var game = Start();
        ObjectId[] all = [Foe(game, cost: "{2}{G}"), Stone(game, P1)];
        Grave(game, Trick("{2}"));
        var it = Held(game, "Urgent Necropsy");
        Say(game, "Choose a target", "Foe|Stone");
        Pool(game, "{2}{B}{G}");
        game.Emit(new PriorityGiven(P0));
        foreach (var cast in game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Card == it).Take(1))
        {
            game.Take(cast, P0);
            Settle(game);
        }
        Assert.True(all.Count(x => In(game, x) == Zone.Graveyard) is 0 or 1 && In(game, all[0]) == Zone.Battlefield);
        Assert.Equal(In(game, all[1]) == Zone.Graveyard, ExileOf(game) == "Trick");
    }

    [Fact]
    public void Chorus_of_the_Conclave_makes_creatures_bigger_for_mana_paid_on_top()
    {
        var game = Start();
        var it = Play(game, "Chorus of the Conclave", "{4}{G}{G}{W}{W}");
        Assert.Equal(("3/8", 0, true), (PT(game, it), Counters(game, it), Has(game, it, "Forestwalk")));
        var mine = As(game, Body("Mine"), "{1}{G}{W}{W}{1}");
        Assert.Equal((3, "5/5"), (Counters(game, mine), PT(game, mine)));
        var plain = As(game, Body("Mine"), "{1}{G}");
        Assert.Equal(0, Counters(game, plain));
        var thing = As(game, Held(game, Thing("Orb", "{1}", "Artifact")), "{1}{1}", left: 1);
        Assert.Equal(0, Counters(game, thing));
        Turn(game, P1);
        Assert.Equal(0, Counters(game, As(game, Body("Theirs", cost: "{1}"), "{1}", by: P1)));
    }

    [Theory]
    [InlineData("none", "a creature", 0)]
    [InlineData("counter", "modified", 1)]
    [InlineData("equipment", "modified", 1)]
    [InlineData("their aura", "", 0)]
    [InlineData("aura", "modified", 1)]
    public void Lethal_Throwdown_draws_a_card_for_a_modified_creature(string modified, string way, int cards)
    {
        var game = Start(new Do("Mine|Foe", says: way));
        var (mine, foe) = (Mine(game, 2, 5), Foe(game));
        if (modified == "counter") Grown(game, mine, 1, "flying");
        if (modified == "equipment") Wear(game, "Bonesplitter", mine);
        if (modified.Contains("aura")) Wear(game, "Pacifism", mine, modified == "aura" ? P0 : P1);
        Say(game, "target", "Foe");
        Play(game, "Lethal Throwdown", "{B}");
        Assert.Equal(("Graveyard,Graveyard", cards), (Zones(game, mine, foe), Hand(game)));
    }

    [Fact]
    public void Primal_Prayers_lets_small_creatures_be_cast_for_energy_at_any_time()
    {
        var game = Start();
        Play(game, "Primal Prayers", "{2}{G}{G}");
        Assert.Equal(2, game.P0().Energy);
        Turn(game, P1);
        ObjectId[] held = [Held(game, Body("Three", cost: "{2}{G}")), Held(game, Body("Four", cost: "{3}{G}")), Held(game, Trick("{1}", "Artifact")), Held(game, Body("Two", cost: "{1}{G}")), Held(game, Body("One", cost: "{G}"))];
        Assert.Equal("True,False,False,True,True", string.Join(",", held.Select(x => For(game, x, ""))));
        As(game, held[0], "");
        Assert.Equal((Zone.Battlefield, 1, false), (In(game, held[0]), game.P0().Energy, For(game, held[1], "{3}{G}")));
        Turn(game, P0);
        As(game, held[3], "");
        Assert.Equal((Zone.Battlefield, 0, false, true), (In(game, held[3]), game.P0().Energy, For(game, held[4], ""), For(game, held[4], "{G}")));
    }

    [Fact]
    public void As_Foretold_pays_for_one_spell_each_turn_up_to_its_counters()
    {
        var game = Start();
        var it = Play(game, "As Foretold", "{2}{U}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep);
        game.Emit(new StepBegan(Step.Main1, P0));
        Assert.Equal(1, Counters(game, it, "time"));
        ObjectId[] held = [Held(game, Trick("{2}")), Held(game, Body("One", cost: "{G}")), Held(game, Trick("{1}", "Instant")), Held(game, Body("X", cost: "{X}{G}"))];
        Assert.Equal("False,True,True,True", string.Join(",", held.Select(x => For(game, x, ""))));
        As(game, held[1], "");
        Assert.Equal((Zone.Battlefield, false), (In(game, held[1]), For(game, held[2], "")));
        Turn(game, P1);
        Assert.False(For(game, held[3], ""));
        As(game, held[2], "");
        Assert.Equal(Zone.Graveyard, In(game, held[2]));
    }

    /// <summary>Has the next d20 come up as said.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
    }

    static string Counted(Game game, ObjectId id) => string.Join(",", (game.State.Object(id).Counters ?? ImmutableDictionary<string, int>.Empty).Where(x => x.Value != 0).OrderBy(x => x.Key).Select(x => $"{x.Value} {x.Key}"));

    static bool Legend(Game game, ObjectId id) => Now(game, id).Supertypes.Contains("Legendary");

    /// <summary>Four card types in a graveyard, the cards of it, or three of them.</summary>
    static ObjectId[] Types(Game game, int count = 4, PlayerId? of = null) =>
        [.. new[] { Trick(name: "Sorcery"), Trick(type: "Instant", name: "Instant"), Thing("Artifact", "{1}", "Artifact"), Thing("Enchantment", "{1}", "Enchantment") }.Take(count).Select(x => Grave(game, x, of))];

    [Fact]
    public void The_Night_of_the_Doctor_destroys_all_creatures_and_brings_a_legend_back_with_a_counter_of_your_choice()
    {
        var game = Start(new Do("Hero"));
        ObjectId[] all = [Mine(game), Foe(game), Stone(game)];
        var (hero, plain) = (Grave(game, Body("Hero") with { Supertypes = ["Legendary"] }), Grave(game, Body("Plain")));
        Grave(game, Body("Theirs") with { Supertypes = ["Legendary"] }, P1);
        var it = Play(game, "The Night of the Doctor", "{4}{W}{W}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield", Zone.Graveyard), (Zones(game, all), In(game, hero)));
        Say(game, "Choose one", "vigilance");
        Turn(game, P1, Step.Draw, Step.Main1);
        Assert.Equal(1, Counters(game, it, "lore"));
        Turn(game, P0, Step.Draw, Step.Main1);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", "1 vigilance", true), (Zones(game, hero, plain, it), Counted(game, hero).ToLowerInvariant(), Has(game, hero, "Vigilance")));
        Assert.Equal((false, false), (Has(game, hero, "Lifelink"), Has(game, hero, "FirstStrike")));
    }

    [Theory]
    [InlineData(1, "Small")]
    [InlineData(9, "Small")]
    [InlineData(10, "Small")]
    [InlineData(19, "Small")]
    [InlineData(20, "Big")]
    public void Myrkuls_Edict_takes_a_creature_of_their_choice_or_on_a_twenty_the_strongest(int roll, string lost)
    {
        var game = Start(new Do(), new Do("Small|Big"));
        ObjectId[] all = [Foe(game, 1, 1, "Small"), Foe(game, 5, 5, "Big"), Foe(game, 4, 9, "Tough"), Mine(game, 9, 9)];
        Load(game, roll);
        Play(game, "Myrkul's Edict", "{1}{B}");
        Assert.Equal(roll, Assert.Single(game.LastDice));
        Assert.Equal((lost, "Myrkul's Edict", 1), (GraveOf(game, P1), GraveOf(game), all.Count(x => In(game, x) == Zone.Graveyard)));
    }

    [Theory]
    [InlineData("Ox|Forest|Gem", 11, "Forest,Ox", 20)]
    [InlineData("Ox|Forest|Gem", 12, "Forest,Ox", 23)]
    [InlineData("Ox|Gem", 7, "Gem,Ox", 28)]
    [InlineData("Ox|Gem", 6, "Gem,Ox", 20)]
    [InlineData("", 20, "", 20)]
    public void Song_of_Inspiration_returns_permanent_cards_and_gains_their_mana_value_on_fifteen(string picks, int roll, string hand, int life)
    {
        var game = Start();
        Grave(game, Body("Ox", cost: "{2}{G}"));
        Grave(game, Thing("Gem", "{5}", "Artifact"));
        Grave(game, "Forest");
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Say(game, "target", picks);
        Load(game, roll);
        Play(game, "Song of Inspiration", "{3}{G}{G}");
        Assert.Equal((hand, life, "Forest,Gem,Ox"), (HandOf(game), Life(game), Offer(game, "target")));
    }

    [Theory]
    [InlineData(true, "20:12")]
    [InlineData(false, "20:14")]
    public void Combat_Celebrant_exerts_herself_once_for_another_combat(bool exert, string lives)
    {
        var game = Start(new Do(yes: exert));
        var it = Play(game, "Combat Celebrant", "{2}{R}");
        Assert.Equal("4/1", PT(game, it));
        var mine = Mine(game);
        game.PlayTurn(P0);
        Assert.Equal((lives, exert ? 2 : 1), (Lives(game), game.Log.OfType<AttackersDeclared>().Count()));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal((exert, false), (Tapped(game, it), Tapped(game, mine)));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.False(Tapped(game, it));
    }

    [Fact]
    public void Hearth_Elemental_costs_less_for_instants_sorceries_and_adventures_in_your_graveyard()
    {
        var game = Start();
        var it = Held(game, "Hearth Elemental // Stoke Genius");
        Assert.Equal((true, false), (Castable(game, it, "{5}{R}"), Castable(game, it, "{4}{R}")));
        Types(game, 2);
        Grave(game, "Hearth Elemental // Stoke Genius");
        Grave(game, Body("Ox"));
        Types(game, 2, P1);
        Assert.Equal((false, true), (Castable(game, it, "{1}{R}"), Castable(game, it, "{2}{R}")));
        foreach (var _ in Enumerable.Range(0, 5)) Grave(game, Trick());
        Assert.Equal((false, true), (Castable(game, it, "{1}"), Castable(game, it, "{R}")));
        As(game, it, "{R}");
        Assert.Equal((Zone.Battlefield, "4/5 Red Creature Elemental"), (In(game, it), Looks(game, it)));
    }

    [Fact]
    public void Stoke_Genius_trades_the_hand_for_two_cards_and_the_Hearth_Elemental_waits_in_exile()
    {
        var game = Start();
        foreach (var name in new[] { "A", "B", "C" }) Held(game, Trick(name: name));
        Deck(game, "Ox:1 Elk:1 Yak:1");
        var it = Back(game, "Hearth Elemental // Stoke Genius", "{1}{R}");
        Assert.Equal((Zone.Exile, "Elk,Ox", "A,B,C"), (In(game, it), HandOf(game), GraveOf(game)));
        Assert.True(Castable(game, it, "{2}{R}"));
        As(game, it, "{2}{R}");
        Assert.Equal("4/5", PT(game, it));
    }

    [Fact]
    public void Pirated_Copy_draws_for_every_creature_of_its_name_that_hits_a_player()
    {
        var game = Start(new Do("Foe"));
        var (foe, other) = (Grown(game, Foe(game, 3, 3, "Foe", "Elk", keywords: "Trample"), 1), Foe(game, name: "Other"));
        var mine = Mine(game);
        var it = Play(game, "Pirated Copy", "{4}{U}");
        Assert.Equal(("3/3 Green Creature Elk Pirate", "Foe", true, "Foe,Mine,Other"), (Looks(game, it), game.State.Object(it).Card.Name, Has(game, it, "Trample"), Offer(game)));
        Hit(game, it, P1, 3);
        Assert.Equal(1, Hand(game));
        Hit(game, it, P1, 3, false);
        Hit(game, mine, P1, 1);
        Hit(game, other, P0, 1);
        Assert.Equal(1, Hand(game));
        Hit(game, foe, P0, 1);
        Assert.Equal((2, 0), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Pirated_Copy_of_nothing_is_a_0_0()
    {
        var game = Start(new Do(yes: false));
        Foe(game);
        Say(game, "", "no");
        Assert.Equal(Zone.Graveyard, In(game, Play(game, "Pirated Copy", "{4}{U}")));
    }

    [Theory]
    [InlineData(2, "Small,Three", "Three", "3/3 Green Creature Bird Elk")]
    [InlineData(1, "Small", "Small", "1/1 Green Creature Bird Elk")]
    [InlineData(0, null, null, "1/1 Blue Creature Bard Bird")]
    public void Mockingbird_mimics_a_creature_no_dearer_than_the_mana_spent(int x, string offered, string name, string looks)
    {
        var game = Start(new Do("Four|Three|Small"));
        Foe(game, 1, 1, "Small", "Elk", "{1}{G}");
        Mine(game, 3, 3, "Three", "Elk", "{2}{G}");
        Foe(game, 4, 4, "Four", "Elk", "{3}{G}");
        Say(game, "Choose X", x.ToString());
        var it = As(game, Held(game, "Mockingbird"), x == 0 ? "{U}" : $"{{{x}}}{{U}}");
        Assert.Equal((looks, true, name ?? "Mockingbird"), (Looks(game, it), Has(game, it, "Flying"), game.State.Object(it).Card.Name));
        if (offered?.Contains(',') != false) Assert.Equal(offered, Offer(game));
    }

    [Theory]
    [InlineData("Mine", "4/4", "2 +1/+1", true)]
    [InlineData("Stone", "", "", false)]
    public void Moritte_of_the_Frost_copies_a_permanent_of_yours_as_a_snowy_legend(string wants, string size, string counters, bool changeling)
    {
        var game = Start(new Do(wants));
        var it = Held(game, "Moritte of the Frost");
        Assert.True(Has(game, it, "Changeling"));
        Mine(game);
        Stone(game);
        Foe(game);
        As(game, it, "{2}{G}{U}{U}");
        var now = Now(game, it);
        Assert.Equal((wants, "Mine,Stone", counters, changeling), (game.State.Object(it).Card.Name, Offer(game), Counted(game, it), Has(game, it, "Changeling")));
        Assert.Equal((true, true, 2), (now.Supertypes.Contains("Legendary"), now.Supertypes.Contains("Snow"), On(game, wants)));
        if (size != "") Assert.Equal(size, PT(game, it));
        else Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Fact]
    public void Moritte_of_the_Frost_keeps_her_changeling_as_a_copy_and_dies_as_nothing()
    {
        var game = Start(new Do("Mine"));
        Mine(game);
        var it = As(game, "Moritte of the Frost", "{2}{G}{U}{U}");
        Foe(game);
        var chief = As(game, "Goblin Chieftain", "{1}{R}{R}");
        Assert.Equal("5/5", PT(game, it));
        game.MoveToZone(chief, Zone.Exile);
        Say(game, "", "no");
        Assert.Equal(Zone.Graveyard, In(game, As(game, "Moritte of the Frost", "{2}{G}{U}{U}")));
    }

    [Fact]
    public void Sakashima_the_Impostor_keeps_the_name_and_goes_home_at_the_next_end_step()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 5, "Foe", "Elk");
        var it = Play(game, "Sakashima the Impostor", "{2}{U}{U}");
        Assert.Equal(("4/5 Green Creature Elk", "Sakashima the Impostor", true, false), (Looks(game, it), game.State.Object(it).Card.Name, Legend(game, it), Legend(game, foe)));
        Pay(game, it, "{2}{U}{U}");
        Assert.Equal(Zone.Battlefield, In(game, it));
        Go(game, Step.End);
        Assert.Equal((Zone.Hand, Zone.Battlefield), (In(game, it), In(game, foe)));
    }

    [Fact]
    public void Sakashima_the_Impostor_copying_nobody_has_no_way_home()
    {
        var game = Start();
        var it = Play(game, "Sakashima the Impostor", "{2}{U}{U}");
        Assert.Equal(("3/1 Blue Creature Human Rogue", false), (Looks(game, it), Offered(game, it, "{2}{U}{U}")));
    }

    [Theory]
    [InlineData("Hero", "1 +1/+1")]
    [InlineData("Jace Beleren", "4 loyalty")]
    public void Spark_Double_copies_a_creature_or_planeswalker_of_yours_with_a_counter_more_and_no_legend(string wants, string counters)
    {
        var game = Start(new Do(wants));
        var hero = Put(game, Body("Hero") with { Supertypes = ["Legendary"] }, P0);
        Walker(game, "Jace Beleren", 1);
        Foe(game);
        Stone(game);
        var it = Play(game, "Spark Double", "{3}{U}");
        Assert.Equal((wants, counters, false, "Hero,Jace Beleren", 2, true), (game.State.Object(it).Card.Name, Counted(game, it), Legend(game, it), Offer(game), On(game, wants), Legend(game, hero)));
    }

    [Theory]
    [InlineData("Hero", "1 charge,2 +1/+1", "4/4 Green Creature Bear")]
    [InlineData("Stone", "3 charge", "Colorless Artifact")]
    [InlineData("", "", "3/3 Blue Creature Shapeshifter")]
    public void Dominion_Saboteur_copies_the_counters_too(string wants, string counters, string looks)
    {
        var game = Start();
        var hero = Grown(game, Grown(game, Put(game, Body("Hero") with { Supertypes = ["Legendary"] }, P1), 2), 1, "charge");
        Grown(game, Stone(game), 3, "charge");
        Charm(game);
        Say(game, "", wants == "" ? "no" : wants);
        var it = Play(game, "Dominion Saboteur", "{4}{U}");
        Assert.Equal((counters, looks, false), (string.Join(",", Counted(game, it).Split(',').Order()), Looks(game, it), Legend(game, it)));
        Assert.Equal(3, game.State.Object(hero).Counters.Values.Sum());
    }

    [Theory]
    [InlineData("Mine", "1 shield")]
    [InlineData("Foe", "")]
    public void Undercover_Operative_has_a_shield_as_a_copy_of_your_own_creature(string wants, string counters)
    {
        var game = Start(new Do(wants));
        Mine(game);
        Foe(game);
        var it = Play(game, "Undercover Operative", "{2}{U}{U}");
        Assert.Equal((wants, counters), (game.State.Object(it).Card.Name, Counted(game, it)));
        Hit(game, it, it, 5);
        Assert.Equal((wants == "Mine" ? Zone.Battlefield : Zone.Graveyard, ""), (In(game, it), Counted(game, it)));
    }

    [Fact]
    public void Mocking_Doppelganger_goads_the_creatures_of_the_name_it_took()
    {
        var game = Start(new Do("Foe"));
        Turn(game, P1);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var mine = Mine(game);
        var it = Way(game, "Mocking Doppelganger", "{3}{U}", null);
        Assert.Equal(("Foe", "2/2", "Foe,Other"), (game.State.Object(it).Card.Name, PT(game, it), Offer(game)));
        Assert.Equal("Foe", Declare(game));
        Assert.True(game.State.Object(foe).Attacking);
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(foe));
        game.MoveToZone(it, Zone.Hand);
        Assert.Equal("", Declare(game));
        Assert.Equal("Battlefield,Battlefield", Zones(game, other, mine));
    }

    [Fact]
    public void Mikey_and_Don_play_lands_and_their_kin_from_the_top_with_a_counter_more()
    {
        var game = Start();
        var it = Put(game, "Mikey & Don, Party Planners");
        game.MoveToZone(it, Zone.Hand);
        As(game, it, "{2}{G}{U}");
        Assert.Equal("3/3", PT(game, it));
        ObjectId[] cards = [Top(game, Body("Bear")), Top(game, Body("Ninja", type: "Human Ninja")), Top(game, "Forest"), Top(game, Body("Turtle", type: "Turtle"))];
        Settle(game);
        Assert.Equal((true, false), (game.State.Object(cards[3]).IsKnownTo(P0), game.State.Object(cards[3]).IsKnownTo(P1)));
        Assert.False(For(game, cards[1], "{1}{G}"));
        As(game, cards[3], "{1}{G}");
        Assert.Equal((1, "3/3"), (Counters(game, cards[3]), PT(game, cards[3])));
        LandFrom(game, cards[2]);
        Assert.Equal(Zone.Battlefield, In(game, cards[2]));
        Tire(game, cards[2]);
        As(game, cards[1], "{1}{G}");
        Assert.Equal((1, false), (Counters(game, cards[1]), For(game, cards[0], "{1}{G}")));
        Assert.Equal(0, Counters(game, As(game, Body("Held", type: "Turtle"), "{1}{G}")));
        Say(game, "", "Mikey & Don, Party Planners", P1);
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(0, game.State.Object(it).Damage);
    }

    [Fact]
    public void Hazezon_Shaper_of_Sand_plays_Deserts_from_the_graveyard_and_raises_Sand_Warriors()
    {
        var game = Start();
        var it = Play(game, "Hazezon, Shaper of Sand", "{R}{G}{W}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Desertwalk")));
        var (desert, forest, theirs) = (Grave(game, "Desert"), Grave(game, "Forest"), Grave(game, "Desert", P1));
        Assert.Equal((true, false, false), (Playable(game, desert), Playable(game, forest), Playable(game, theirs)));
        LandFrom(game, desert);
        Assert.Equal((Zone.Battlefield, "1/1 White Red Green Creature Sand Warrior, 1/1 White Red Green Creature Sand Warrior"), (In(game, desert), Made(game)));
        Enter(game, "Desert", P1);
        Enter(game, "Forest");
        Assert.Equal(2, Tokens(game).Count);
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
    }

    [Fact]
    public void Aether_Web_lets_a_creature_catch_what_flies_and_what_is_a_shadow()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var (shade, flier) = (Foe(game, 1, 1, "Shade", keywords: "Shadow"), Foe(game, 1, 1, "Flier", keywords: "Flying"));
        Turn(game, P1);
        var it = Way(game, "Aether Web", "{1}{G}", null);
        Assert.Equal((mine, "3/3", true), (game.State.Object(it).AttachedTo, PT(game, mine), Has(game, mine, "Reach")));
        Declare(game, shade, flier);
        Assert.Equal("", Blocks(game, (other, shade)));
        Assert.Equal("Mine", Blocks(game, (mine, shade)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(flier));
        Declare(game, flier);
        Assert.Equal("Mine", Blocks(game, (mine, flier)));
    }

    [Fact]
    public void Ghoulish_Impetus_goads_its_bearer_and_comes_back_for_another()
    {
        var game = Start(new Do("Foe|Other"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        var it = Play(game, "Ghoulish Impetus", "{2}{B}");
        Assert.Equal((foe, "3/3", true, false), (game.State.Object(it).AttachedTo, PT(game, foe), Has(game, foe, "Deathtouch"), Has(game, other, "Deathtouch")));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game));
        game.Emit(new CombatEnded());
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Go(game, Step.End);
        Assert.Equal((Zone.Battlefield, other, P0), (In(game, it), game.State.Object(it).AttachedTo, Whose(game, it)));
    }

    [Fact]
    public void Ghoulish_Impetus_stays_away_when_it_was_destroyed_by_itself()
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        var it = Play(game, "Ghoulish Impetus", "{2}{B}");
        Dies(game, it);
        Go(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sandstorm_Crasher_exerted_brings_a_copy_of_a_creature_into_the_attack(bool exert)
    {
        var game = Start(new Do("Mine", yes: exert));
        var it = Play(game, "Sandstorm Crasher", "{3}{R}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Trample")));
        Grown(game, Mine(game, 4, 4), 1);
        Foe(game);
        Declare(game, it);
        Assert.Equal(exert ? "4/4 Green Creature Bear True True" : "", string.Join(";", Tokens(game).Select(x => $"{Looks(game, x.Id)} {x.Tapped} {x.Attacking}")));
        if (exert) Assert.Equal("Mine,Sandstorm Crasher", Offer(game));
        Blocks(game);
        Strike(game);
        Assert.Equal(exert ? "20:13" : "20:17", Lives(game));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Turn(game, P0, Step.Untap);
        Assert.Equal(exert, Tapped(game, it));
    }

    [Theory]
    [InlineData(true, "Graveyard")]
    [InlineData(false, "Battlefield")]
    public void Gelatinous_Cube_engulfs_a_creature_and_may_dissolve_it(bool dissolved, string zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: "{2}{G}");
        Foe(game, name: "Slime", type: "Ooze");
        Stone(game, P1);
        Mine(game);
        var second = Foe(game, name: "Second");
        var it = Play(game, "Gelatinous Cube", "{2}{B}{B}");
        Assert.Equal(("4/3", Zone.Exile, "Foe,Second"), (PT(game, it), In(game, foe), Offer(game)));
        if (dissolved)
        {
            Say(game, "Choose X", "3");
            Pay(game, it, "{3}{B}", x: true);
            Assert.Equal(("Foe", "20:20"), (GraveOf(game, P1), Lives(game)));
        }
        Dies(game, it);
        Assert.Equal((zone, Zone.Battlefield), (Zones(game, foe), In(game, second)));
    }

    [Fact]
    public void Galactus_Devourer_of_Worlds_must_attack_unless_his_herald_is_there()
    {
        var game = Start(new Do("Stone"));
        var stone = Stone(game, P1);
        var it = Play(game, "Galactus, Devourer of Worlds", "{10}");
        Assert.Equal(("12/12", Zone.Exile, "True,True,True"), (PT(game, it), In(game, stone), string.Join(",", new[] { "Flying", "Trample", "Indestructible" }.Select(x => Has(game, it, x)))));
        var mine = Mine(game);
        Assert.Equal("Galactus, Devourer of Worlds", Declare(game));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Foe(game, name: "Silver Surfer, Galactus's Herald");
        Assert.Equal("Galactus, Devourer of Worlds", Declare(game));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Mine(game, name: "Silver Surfer, Galactus's Herald");
        Assert.Equal("", Declare(game));
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Case_of_the_Crimson_Pulse_is_solved_with_an_empty_hand_and_renews_it_each_upkeep(bool solved)
    {
        var game = Start(new Do("Junk"));
        Held(game, Trick(name: "Junk"));
        Held(game, Trick(name: "Kept"));
        Deck(game, "Ox:1 Elk:1 Yak:1 Emu:1 Gnu:1");
        var it = Play(game, "Case of the Crimson Pulse", "{2}{R}");
        Assert.Equal(("Elk,Kept,Ox", "Junk"), (HandOf(game), GraveOf(game)));
        if (solved) foreach (var id in game.P0().Hand) game.MoveToZone(id, Zone.Exile);
        Turn(game, P1, Step.End);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(solved ? 0 : 3, Hand(game));
        Go(game, Step.End);
        if (solved) Held(game, Trick(name: "New"));
        Turn(game, P1, Step.Upkeep);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(solved ? ("Emu,Yak", "Junk,New") : ("Elk,Kept,Ox", "Junk"), (HandOf(game), GraveOf(game)));
        Assert.Equal(1, On(game, "Case of the Crimson Pulse"));
    }

    [Fact]
    public void Death_Tyrant_raises_a_Zombie_for_your_dead_attackers_and_their_dead_blockers()
    {
        var game = Start();
        var it = Play(game, "Death Tyrant", "{4}{B}");
        Assert.Equal(("4/6", true), (PT(game, it), Has(game, it, "Menace")));
        var (mine, foe, idle) = (Mine(game), Foe(game), Foe(game, name: "Idle"));
        Fight(game, [mine], (foe, mine));
        Assert.Equal("Graveyard,Graveyard", Zones(game, mine, foe));
        Assert.Equal("2/2 Black Creature Zombie, 2/2 Black Creature Zombie", Made(game));
        Dies(game, idle);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        var (attacker, blocker) = (Foe(game), Mine(game));
        Fight(game, [attacker], (blocker, attacker));
        Assert.Equal(("Graveyard,Graveyard", 2), (Zones(game, attacker, blocker), Tokens(game).Count));
    }

    [Fact]
    public void Death_Tyrant_comes_back_tapped()
    {
        var game = Start();
        var it = Grave(game, "Death Tyrant");
        Pay(game, it, "{5}{B}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
    }

    [Theory]
    [InlineData(2, "Mine|Two", "3/3,3/3", "5/5", 0)]
    [InlineData(2, "Mine", "4/4,2/2", "5/5", 0)]
    [InlineData(5, "Mine", "7/7,2/2", "8/8", 1)]
    public void Broodlord_grows_with_X_and_shares_as_much_with_your_others(int x, string targets, string sizes, string size, int cards)
    {
        var game = Start();
        var (mine, two) = (Mine(game), Mine(game, name: "Two"));
        Foe(game);
        Say(game, "target", targets);
        Say(game, "Choose X", x.ToString());
        var it = As(game, "Broodlord", $"{{{x + 3}}}{{G}}");
        Assert.Equal((sizes, size, cards, "Mine,Two"), ($"{PT(game, mine)},{PT(game, two)}", PT(game, it), Hand(game), Offer(game, "target")));
    }

    [Fact]
    public void Graha_Tia_Scion_Reborn_makes_one_Hero_a_turn_for_life()
    {
        var game = Start();
        var it = Play(game, "G'raha Tia, Scion Reborn", "{W}{U}{B}");
        Assert.Equal(("2/3", true), (PT(game, it), Has(game, it, "Lifelink")));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("", Made(game));
        Say(game, "life", "no");
        As(game, Trick("{2}"), "{2}");
        Assert.Equal(("", 20), (Made(game), Life(game)));
        Say(game, "life", "yes");
        As(game, Trick("{3}"), "{3}");
        Assert.Equal(("4/4 Colorless Creature Hero", 17), (Made(game), Life(game)));
        As(game, Trick("{1}"), "{1}");
        Assert.Equal((1, 17), (Tokens(game).Count, Life(game)));
        Turn(game, P1);
        As(game, Trick("{1}", "Instant"), "{1}", by: P1);
        Assert.Equal((1, 17), (Tokens(game).Count, Life(game)));
        As(game, Trick("{1}", "Instant"), "{1}");
        Assert.Equal((2, 16), (Tokens(game).Count, Life(game)));
    }

    [Fact]
    public void The_Sixth_Doctor_copies_the_first_historic_spell_of_each_turn_without_its_legend()
    {
        var game = Start();
        var it = Play(game, "The Sixth Doctor", "{4}{G}{U}");
        Assert.Equal((3, 0), (Now(game, it).Power, Tokens(game).Count));
        As(game, Body("Ox"), "{1}{G}");
        Assert.Empty(Tokens(game));
        var hero = As(game, Body("Hero") with { Supertypes = ["Legendary"] }, "{1}{G}");
        var copy = Assert.Single(Tokens(game));
        Assert.Equal(("Hero", 2, true, false), (copy.Card.Name, On(game, "Hero"), Legend(game, hero), Legend(game, copy.Id)));
        As(game, Thing("Orb", "{1}", "Artifact"), "{1}");
        Assert.Single(Tokens(game));
        Turn(game, P1);
        As(game, Thing("Orb", "{1}", "Artifact") with { Keywords = ["Flash"] }, "{1}");
        Assert.Equal(3, On(game, "Orb"));
    }

    [Fact]
    public void Ardyn_the_Usurper_makes_Demons_of_the_dead_at_your_combats()
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Ardyn, the Usurper", "{5}{B}{B}{B}");
        Assert.Equal(("4/4", false), (PT(game, it), Has(game, it, "Haste")));
        Go(game, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        var (dead, own) = (Grave(game, Body("Dead", 1, 1, "Elk", "{G}", "Flying"), P1), Grave(game, Body("Own")));
        Grave(game, Trick());
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("Exile,Graveyard", "Dead,Own", "Dead", "5/5 Black Creature Demon"), (Zones(game, dead, own), Offer(game), game.State.Object(token).Card.Name, Looks(game, token)));
        Assert.Equal("True,True,True,True", string.Join(",", new[] { "Flying", "Menace", "Lifelink", "Haste" }.Select(x => Has(game, token, x))));
        Say(game, "target", "");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((1, Zone.Graveyard), (Tokens(game).Count, In(game, own)));
    }

    [Theory]
    [InlineData("lose", 16, "")]
    [InlineData("create", 20, "3/3 Colorless Artifact Creature Golem")]
    public void The_Master_Gallifreys_End_has_the_opponent_choose_between_life_and_a_copy(string choice, int life, string made)
    {
        var game = Start(new Do(), new Do(says: choice));
        var it = Play(game, "The Master, Gallifrey's End", "{2}{B}{R}");
        Assert.Equal("4/3", PT(game, it));
        ObjectId[] others = [Mine(game), Stone(game), Put(game, Golem("Theirs"), P1), Put(game, Golem("Tok") with { IsToken = true }, P0)];
        foreach (var id in others) Dies(game, id);
        Assert.Equal((20, 0), (Life(game, P1), Tokens(game).Count));
        var golem = Put(game, Golem("Golem", 3, 3), P0);
        Dies(game, golem);
        Assert.Equal((life, made, Zone.Exile), (Life(game, P1), Made(game), In(game, golem)));
        Say(game, "exile", "no");
        var second = Put(game, Golem("Golem", 3, 3), P0);
        Dies(game, second);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, second)));
    }

    [Fact]
    public void River_Song_draws_from_the_bottom_and_punishes_those_who_look_ahead()
    {
        var game = Start();
        Only(game, "Ox:1 Elk:1 Yak:1 Emu:1");
        var it = Play(game, "River Song", "{1}{U}{R}");
        Assert.Equal("2/2", PT(game, it));
        Draws(game, 2);
        Assert.Equal(("Emu,Yak", "Ox"), (HandOf(game), Topmost(game)));
        As(game, "Opt", "{U}");
        Assert.Equal(("2/2", "20:20"), (PT(game, it), Lives(game)));
        var before = Topmost(game, P1);
        Turn(game, P1);
        As(game, "Opt", "{U}", by: P1);
        Assert.Equal(("3/3", "20:17", before), (PT(game, it), Lives(game), HandOf(game, P1)));
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal(("4/4", "20:13"), (PT(game, it), Lives(game)));
        As(game, "Curate", "{1}{U}", by: P1);
        Assert.Equal(("5/5", "20:8"), (PT(game, it), Lives(game)));
    }

    [Fact]
    public void Ms_Marvel_Kamala_Khan_draws_and_grows_with_the_hand_when_a_creature_of_yours_is_targeted()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ms. Marvel, Kamala Khan", "{2}{U}");
        Assert.Equal(("1/4", true, true), (PT(game, it), Has(game, it, "Reach"), Has(game, it, "Vigilance")));
        Mine(game);
        foreach (var _ in Enumerable.Range(0, 8)) Held(game, Trick("{9}"));
        As(game, "Giant Growth", "{G}", settle: false);
        Settle(game);
        Assert.Equal((9, "9/4"), (Hand(game), PT(game, it)));
        Held(game, Trick());
        Assert.Equal("10/4", PT(game, it));
        Foe(game);
        Say(game, "", "Foe");
        As(game, "Shock", "{R}");
        Assert.Equal(10, Hand(game));
        Turn(game, P1);
        Assert.Equal((10, "1/4"), (Hand(game), PT(game, it)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(10, Hand(game));
    }

    [Fact]
    public void Kimahri_Valiant_Guardian_takes_the_shape_of_one_foe_after_another()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Kimahri, Valiant Guardian", "{2}{G}{U}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Vigilance")));
        var (foe, next) = (Foe(game, 5, 1, "Foe", "Elk", "{R}", "Trample"), Foe(game, 1, 7, "Next", "Emu", "{W}"));
        Mine(game);
        Go(game, Step.BeginCombat);
        string Name(ObjectId id) => Characteristics.AsCopied(game.State, game.State.Object(id)).Card.Name;
        Assert.Equal(("6/2 Red Creature Elk", "Kimahri, Valiant Guardian", true, "Foe,Next"), (Looks(game, it), Name(it), Tapped(game, foe), Offer(game)));
        Assert.Equal((true, true, false), (Has(game, it, "Vigilance"), Has(game, it, "Trample"), Tapped(game, next)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("6/2", PT(game, it));
        Say(game, "Choose a target", "Next");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal(("3/9 White Creature Emu", "Kimahri, Valiant Guardian", true, true, false), (Looks(game, it), Name(it), Tapped(game, next), Has(game, it, "Vigilance"), Has(game, it, "Trample")));
        Say(game, "Choose a target", "Foe");
        Say(game, "become", "no");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal("4/10 White Creature Emu", Looks(game, it));
    }

    [Theory]
    [InlineData(true, "Foe", "Graveyard", 2)]
    [InlineData(true, "", "Battlefield", 0)]
    [InlineData(false, "Foe", "Battlefield", 0)]
    public void Ace_Fearless_Rebel_blows_up_an_artifact_to_fight(bool sacrifices, string target, string zone, int damage)
    {
        var game = Start(new Do("Stone", yes: sacrifices));
        var it = Play(game, "Ace, Fearless Rebel", "{3}{G}");
        Assert.Equal("2/2", PT(game, it));
        var (stone, foe, mine) = (Stone(game), Foe(game, 2, 3), Mine(game));
        if (sacrifices) Say(game, "target", target);
        else Say(game, "", "no");
        Declare(game, it);
        Assert.Equal((sacrifices ? Zone.Graveyard : Zone.Battlefield, zone, damage, sacrifices ? "3/3" : "2/2"), (In(game, stone), Zones(game, foe), game.State.Object(it).Damage, PT(game, it)));
        Assert.Equal(Zone.Battlefield, In(game, mine));
    }

    [Fact]
    public void Jotun_Grunt_eats_two_more_cards_of_one_graveyard_each_upkeep()
    {
        var game = Start();
        var it = Play(game, "Jötun Grunt", "{1}{W}");
        Assert.Equal("4/4", PT(game, it));
        var mine = new[] { "A", "B" }.Select(x => Grave(game, Trick(name: x))).ToArray();
        var theirs = new[] { "C", "D", "E", "F" }.Select(x => Grave(game, Trick(name: x), P1)).ToArray();
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 6), (Counters(game, it, "age"), mine.Concat(theirs).Count(x => In(game, x) == Zone.Graveyard)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 1, 4), (In(game, it), Counters(game, it, "age"), mine.Concat(theirs).Count(x => In(game, x) == Zone.Graveyard)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 2, 0), (In(game, it), Counters(game, it, "age"), mine.Concat(theirs).Count(x => In(game, x) == Zone.Graveyard)));
        Assert.Equal(("A,B", "C,D,E,F"), (Bottoms(game, 2), Bottoms(game, 4, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Jotun_Grunt_cannot_take_a_card_from_each_graveyard()
    {
        var game = Start();
        var it = Put(game, "Jötun Grunt");
        ObjectId[] cards = [Grave(game, Trick()), Grave(game, Trick(), P1)];
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, [it, .. cards]));
    }

    [Fact]
    public void Infernal_Darkness_turns_all_mana_black_and_costs_black_mana_and_life()
    {
        var game = Start();
        var it = Play(game, "Infernal Darkness", "{2}{B}{B}");
        var (forest, plains) = (Put(game, "Forest"), Put(game, "Plains", P1));
        Assert.Equal(("B", "B"), (TapsFor(game, forest), TapsFor(game, plains)));
        game.Emit(new Untapped(forest));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 19, true), (In(game, it), Life(game), Tapped(game, forest)));
        game.Emit(new Untapped(forest));
        Put(game, "Island");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, 17, 2), (In(game, it), Life(game), Counters(game, it, "age")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 17), (In(game, it), Life(game)));
    }

    [Fact]
    public void Roaring_Earth_grows_a_creature_with_each_land_and_channels_a_land_to_life()
    {
        var game = Start(new Do("Mine|Forest"));
        Play(game, "Roaring Earth", "{1}{G}");
        var (mine, foe) = (Mine(game), Foe(game));
        var land = PlayLand(game, "Forest");
        Enter(game, "Plains", P1);
        Assert.Equal(("3/3", "2/2"), (PT(game, mine), PT(game, foe)));
        Tire(game, land);
        var hand = Held(game, "Roaring Earth");
        Say(game, "Choose X", "3");
        Pay(game, hand, "{3}{G}{G}", x: true);
        Assert.Equal((Zone.Graveyard, "3/3 Green Creature Land Forest Spirit", true, 3), (In(game, hand), Looks(game, land), Has(game, land, "Haste"), Counters(game, land)));
        Turn(game, P1);
        Assert.Equal(("3/3 Green Creature Land Forest Spirit", "G"), (Looks(game, land), TapsFor(game, land)));
    }

    [Fact]
    public void Paladin_of_Prahv_gains_life_for_damage_and_forecasts_it_from_the_hand()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Paladin of Prahv", "{4}{W}{W}");
        var foe = Foe(game, 1, 9);
        Hit(game, it, P1, 3);
        Hit(game, it, foe, 2);
        Assert.Equal(("3/4", "25:17"), (PT(game, it), Lives(game)));
        var (hand, mine) = (Held(game, "Paladin of Prahv"), Mine(game));
        Assert.False(Offered(game, hand, "{1}{W}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, hand, "{1}{W}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, hand, "{1}{W}");
        Assert.Equal((Zone.Hand, false), (In(game, hand), Offered(game, hand, "{1}{W}")));
        Hit(game, mine, P1, 2);
        Hit(game, mine, foe, 1);
        Assert.Equal("28:15", Lives(game));
        Turn(game, P1);
        Hit(game, mine, P1, 2);
        Assert.Equal("28:13", Lives(game));
    }

    [Theory]
    [InlineData("Forest", "P0", false)]
    [InlineData("Forest", "P1", true)]
    public void Shifting_Woodland_enters_tapped_without_a_Forest(string land, string whose, bool tapped)
    {
        var game = Start();
        Put(game, land, whose == "P0" ? P0 : P1);
        var it = PlayLand(game, "Shifting Woodland");
        Assert.Equal((tapped, "G"), (Tapped(game, it), TapsFor(game, it)));
    }

    [Fact]
    public void Shifting_Woodland_becomes_a_permanent_card_of_your_graveyard_until_the_turn_ends()
    {
        var game = Start(new Do("Dead"));
        var it = Put(game, "Shifting Woodland");
        Tire(game, it);
        var three = Types(game, 3);
        Types(game, 4, P1);
        Assert.False(Offered(game, it, "{2}{G}{G}"));
        Grave(game, Body("Dead", 4, 5, "Elk", keywords: "Trample"));
        Pay(game, it, "{2}{G}{G}");
        Assert.Equal(("4/5 Green Creature Elk", true, "Artifact,Dead"), (Looks(game, it), Has(game, it, "Trample"), Offer(game)));
        game.MoveToZone(three[0], Zone.Exile);
        Assert.Equal("4/5 Green Creature Elk", Looks(game, it));
        Turn(game, P1);
        Assert.Equal(("Colorless Land", Zone.Battlefield), (Looks(game, it), In(game, it)));
    }

    [Theory]
    [InlineData(true, "{3}{W}")]
    [InlineData(false, "{4}{W}{W}")]
    public void Donald_Blake_Guise_of_Thor_becomes_a_God_once_and_cheaper_as_he_comes(bool now, string cost)
    {
        var game = Start();
        var it = Play(game, "Donald Blake, Guise of Thor", "{1}{W}");
        Assert.Equal(("1/3 White Creature Doctor Human", true), (Looks(game, it), Has(game, it, "Lifelink")));
        if (!now)
        {
            Turn(game, P1);
            Turn(game, P0);
        }
        Pay(game, it, cost);
        Assert.Equal(("3/5 White Creature God Hero Warrior", true, true, true), (Looks(game, it), Has(game, it, "Flying"), Has(game, it, "Lifelink"), Legend(game, it)));
        Assert.Equal((2, 1), (Counters(game, it), Counters(game, it, "flying")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("3/5 White Creature God Hero Warrior", false), (Looks(game, it), Offered(game, it, "{4}{W}{W}")));
    }

    [Theory]
    [InlineData(true, "4/4")]
    [InlineData(false, "1/2")]
    public void Sita_Varma_Masked_Racer_lends_her_power_to_the_others_once(bool lends, string size)
    {
        var game = Start();
        var it = Play(game, "Sita Varma, Masked Racer", "{G}{U}");
        Assert.Equal("2/3", PT(game, it));
        var (mine, foe) = (Mine(game, 1, 2), Foe(game));
        Say(game, "Choose X", "2");
        Say(game, "power", lends ? "yes" : "no");
        Pay(game, it, "{2}{G}{G}{U}", x: true);
        Assert.Equal(("4/5", size, "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(("4/5", "1/2", false), (PT(game, it), PT(game, mine), Offered(game, it, "{2}{G}{G}{U}")));
    }

    [Theory]
    [InlineData(4, 6)]
    [InlineData(3, 3)]
    public void Vnwxt_Verbose_Host_draws_double_at_max_speed(int speed, int cards)
    {
        var game = Start();
        var it = Play(game, "Vnwxt, Verbose Host", "{1}{U}");
        Assert.Equal(("0/4", 1), (PT(game, it), game.P0().Speed));
        game.Emit(new SpeedChanged(P0, speed, game.State.Turn));
        Draws(game, 3);
        Draws(game, 1, P1);
        Assert.Equal((cards, 1), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Vnwxt_Verbose_Host_speeds_up_and_keeps_every_card()
    {
        var game = Start();
        var it = Put(game, "Vnwxt, Verbose Host");
        Settle(game);
        foreach (var _ in Enumerable.Range(0, 9)) Held(game, Trick("{9}"));
        game.Emit(new LifeChanged(P1, -1, "test"));
        Settle(game);
        game.Emit(new LifeChanged(P1, -1, "test"));
        Settle(game);
        Assert.Equal(2, game.P0().Speed);
        Turn(game, P1);
        Assert.Equal((9, Zone.Battlefield), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(3, "Demon", "Fiend")]
    [InlineData(4, "Forest,Fiend,Rune", "Rune")]
    public void Demonic_Counsel_finds_a_Demon_or_with_delirium_any_card(int types, string offered, string found)
    {
        var game = Start(new Do("Rune|Fiend"));
        Only(game, "Rune:1:Sorcery Forest");
        Top(game, Body("Fiend", type: "Demon"));
        Types(game, types);
        Types(game, 4, P1);
        Play(game, "Demonic Counsel", "{1}{B}");
        Assert.Equal((found, true, types == 3), (HandOf(game), Shuffled(game), game.Log.OfType<Revealed>().Any(x => x.To is null)));
        if (types == 4) Assert.Equal(offered.Split(',').Order(), Offer(game).Split(','));
    }

    [Theory]
    [InlineData(1, 20)]
    [InlineData(2, 14)]
    public void Olorins_Searing_Light_exiles_their_strongest_creature_and_burns_for_its_power(int spells, int life)
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Grown(game, Foe(game, 5, 5, "Big"), 1), Foe(game, 5, 5, "Next"), Mine(game, 9, 9)];
        Types(game, spells);
        Types(game, 2, P1);
        Play(game, "Olórin's Searing Light", "{2}{R}{W}");
        Assert.Equal(("Battlefield,Exile,Battlefield,Battlefield", life), (Zones(game, all), Life(game, P1)));
    }

    [Fact]
    public void Surge_of_Brilliance_counts_the_spells_you_cast_from_elsewhere_and_itself_when_foretold()
    {
        var game = Start();
        As(game, Trick(), "{1}");
        Play(game, "Surge of Brilliance", "{1}{U}");
        Assert.Equal(0, Hand(game));
        var it = Held(game, "Surge of Brilliance");
        As(game, it, "{2}", "foretell");
        Assert.Equal((Zone.Exile, true), (In(game, it), game.State.Object(it).FaceDown));
        Turn(game, P1);
        As(game, As(game, "Think Twice", "{1}{U}"), "{2}{U}", "with flashback");
        Assert.Equal(2, Hand(game));
        As(game, it, "{1}{U}", "foretold");
        Assert.Equal(4, Hand(game));
    }

    [Theory]
    [InlineData(6, "True,False,False,False")]
    [InlineData(5, "True,True,True,False")]
    public void Faiths_Shield_guards_a_permanent_or_at_five_life_you_and_all_of_yours(int life, string guarded)
    {
        var game = Start(new Do("Mine", says: "Red"), new Do("P0"));
        game.Emit(new LifeChanged(P0, life - 20, "test"));
        ObjectId[] all = [Mine(game), Mine(game, name: "Two"), Put(game, "Forest"), Foe(game)];
        Play(game, "Faith's Shield", "{W}");
        Assert.Equal((guarded, false), (string.Join(",", all.Select(x => Has(game, x, "ProtectionFromRed"))), Has(game, all[0], "ProtectionFromBlue")));
        var red = Foe(game, cost: "{R}");
        Hit(game, red, P0, 1, false);
        Assert.Equal(life == 5 ? 5 : 5, Life(game));
        Turn(game, P1);
        Assert.False(Has(game, all[0], "ProtectionFromRed"));
        Hit(game, red, P0, 1, false);
        Assert.Equal(4, Life(game));
    }

    [Fact]
    public void Sanity_Grinding_mills_for_the_blue_symbols_among_ten_cards()
    {
        var game = Start();
        foreach (var _ in Enumerable.Range(0, 2)) Top(game, Body("Deep", cost: "{U}{U}{U}"));
        foreach (var cost in new[] { "{U}{U}", "{1}{U}", "{U/R}{2}", "{G}", "{3}", "{1}", "{1}", "{1}", "{1}", "{1}" }) Top(game, Body("Card", cost: cost));
        Play(game, "Sanity Grinding", "{U}{U}{U}");
        Assert.Equal((4, 36, 52, "Deep"), (game.P1().Graveyard.Count, Library(game, P1), Library(game), Topmost(game)));
        Assert.Equal(string.Join(",", Enumerable.Repeat("Card", 10)), Bottoms(game, 10));
    }

    [Theory]
    [InlineData("truth", "consequences", 1, 17)]
    [InlineData("truth", "truth", 2, 20)]
    [InlineData("consequences", "consequences", 0, 14)]
    public void Truth_or_Consequences_draws_for_truth_and_burns_for_consequences(string mine, string theirs, int cards, int life)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        Play(game, "Truth or Consequences", "{2}{U}{R}");
        Assert.Equal((cards, 20, life), (Hand(game), Life(game), Life(game, P1)));
    }

    [Fact]
    public void Mob_Verdict_burns_the_opponent_and_their_creatures_and_draws_you_a_card_for_their_vote()
    {
        var game = Start();
        ObjectId[] all = [Foe(game), Foe(game, 1, 3, "Tough"), Mine(game), Walker(game, "Jace Beleren", 3, P1)];
        Play(game, "Mob Verdict", "{2}{R}{R}");
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Battlefield", "20:18", 1, 0, 2), (Zones(game, all), Lives(game), Hand(game), Hand(game, P1), game.State.Object(all[1]).Damage));
    }

    [Theory]
    [InlineData("{3}{G}{U}", "Two")]
    [InlineData("{R}{W}{1}{G}{U}", "Two,Four")]
    public void Bring_to_Light_casts_a_card_up_to_the_colors_spent(string mana, string offered)
    {
        var game = Start(new Do("Four|Two"));
        Only(game, "Forest");
        foreach (var (name, cost) in new[] { ("Two", "{1}{G}"), ("Four", "{3}{G}"), ("Five", "{4}{G}") }) Top(game, Body(name, cost: cost));
        Top(game, Thing("Gem", "{1}", "Artifact"));
        As(game, "Bring to Light", mana);
        Assert.Equal((1, true, string.Join(",", offered.Split(',').Order()), ""), (On(game, offered.Split(',')[^1]), Shuffled(game), Offer(game) ?? "Two", ExileOf(game)));
    }

    [Fact]
    public void Bring_to_Light_leaves_an_uncast_card_in_exile()
    {
        var game = Start(new Do("Two", yes: false));
        Only(game, "Two:2 Forest");
        As(game, "Bring to Light", "{3}{G}{U}");
        Assert.Equal(("Two", 0), (ExileOf(game), On(game, "Two")));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void Patchwork_Beastie_fights_only_with_delirium_and_mills_toward_it(int types, bool fights)
    {
        var game = Start();
        var it = Play(game, "Patchwork Beastie", "{G}");
        Assert.Equal("3/3", PT(game, it));
        Types(game, types);
        Types(game, 4, P1);
        Assert.Equal(fights ? "Patchwork Beastie" : "", Declare(game, it));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Turn(game, P1);
        var foe = Foe(game);
        Declare(game, foe);
        Assert.Equal(fights ? "Patchwork Beastie" : "", Blocks(game, (it, foe)));
        var top = Deck(game, "Ox:1")[0];
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, top));
        Say(game, "", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(types + 1, game.P0().Graveyard.Count);
    }

    [Theory]
    [InlineData(3, 7)]
    [InlineData(4, 3)]
    public void Winter_Misanthropic_Guide_shrinks_their_hand_by_the_card_types_in_your_graveyard(int types, int kept)
    {
        var game = Start(new Do(), new Do("Winter, Misanthropic Guide", yes: false));
        var it = Play(game, "Winter, Misanthropic Guide", "{1}{B}{R}{G}");
        Assert.Equal("3/4", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, 2), (Hand(game), Hand(game, P1)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(0, game.State.Object(it).Damage);
        Types(game, types);
        foreach (var id in game.P0().Hand) game.MoveToZone(id, Zone.Exile);
        foreach (var _ in Enumerable.Range(0, 7)) Held(game, Trick());
        foreach (var _ in Enumerable.Range(0, 7)) Held(game, Trick(), P1);
        Turn(game, P1);
        Assert.Equal(7, Hand(game));
        Turn(game, P0);
        Assert.Equal((7, kept), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Foe", "Graveyard", "Battlefield")]
    [InlineData("", "Battlefield", "Battlefield")]
    public void Highcliff_Felidar_destroys_their_strongest_creature_and_never_yours(string foe, string theirs, string yours)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, weak) = (Mine(game, 9, 9), Foe(game, 1, 1, "Weak"));
        var strong = Foe(game, 5, 5);
        if (foe == "")
        {
            game.MoveToZone(strong, Zone.Exile);
            game.MoveToZone(weak, Zone.Exile);
        }
        var it = Play(game, "Highcliff Felidar", "{5}{W}{W}");
        Assert.Equal((yours, Zone.Battlefield), (Zones(game, mine), In(game, it)));
        if (foe != "") Assert.Equal((theirs, Zone.Battlefield), (Zones(game, strong), In(game, weak)));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Conduit_of_Worlds_leaves_you_your_spells_when_the_card_was_not_cast(bool agrees, bool lands)
    {
        var game = Start(new Do("Dead", yes: agrees));
        var it = Put(game, "Conduit of Worlds");
        var dead = Grave(game, Body("Dead", cost: "{1}{G}"));
        if (lands) foreach (var _ in new[] { 1, 2 }) Put(game, "Forest");
        Pay(game, it, "{T}", x: true);
        Assert.Equal((Zone.Graveyard, false, true), (In(game, dead), For(game, dead, "{1}{G}"), For(game, Held(game, Trick("{1}", "Instant")), "{1}")));
    }

    [Fact]
    public void Grimoire_Thief_shows_its_exiled_cards_to_whoever_controls_it()
    {
        var game = Start();
        var it = Play(game, "Grimoire Thief", "{U}{U}");
        var cards = Deck(game, "Ox:3 Rune:1:Instant Elk:2 Rest:1", P1);
        Declare(game, it);
        Assert.Equal((Zone.Exile, true, false), (In(game, cards[0]), game.State.Object(cards[0]).IsKnownTo(P0), game.State.Object(cards[0]).IsKnownTo(P1)));
        game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal((true, true), (game.State.Object(cards[0]).FaceDown, game.State.Object(cards[0]).IsKnownTo(P1)));
    }

    [Theory]
    [InlineData(0, 3, "3/5", 3)]
    [InlineData(1, 1, "1/3", 3)]
    public void Incubation_Druid_adapts_only_without_a_counter(int before, int after, string size, int made)
    {
        var game = Start(new Do(says: "Green"));
        var it = Play(game, "Incubation Druid", "{1}{G}");
        Grown(game, it, before);
        Pay(game, it, "{3}{G}{G}", "adapt");
        Lands(game, "Forest");
        Assert.Equal((after, size), (Counters(game, it), PT(game, it)));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().First(x => x.Source == it && x.Color == Color.Green), P0);
        Assert.Equal(made, game.P0().Pool.Total);
    }
}
