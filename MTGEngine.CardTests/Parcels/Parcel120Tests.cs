using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 120: twenty-six cards whose abilities have a shape no other test shows.</summary>
public sealed class Parcel120Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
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

    [Theory]
    [InlineData("", 20, true)]
    [InlineData("Legendary", 20, false)]
    public void Stunning_Strike_taps_an_attacker_takes_it_out_of_combat_and_holds_it_unless_it_is_legendary(string super, int life, bool held)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Body("Foe", 3, 3, keywords: "Vigilance") with { Supertypes = super == "" ? [] : [super] }, P1);
        var other = Foe(game, 1, 1, "Other", keywords: "Vigilance");
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
        Assert.False(Tapped(game, foe));
        var it = Way(game, "Stunning Strike", "{2}{U}", null);
        Assert.Equal((foe, true, "", false), (game.State.Object(it).AttachedTo.Value, Tapped(game, foe), Attacking(game), Tapped(game, other)));
        Blocks(game);
        Strike(game);
        Assert.Equal(life, Life(game));
        Turn(game, P0, Step.Untap);
        Turn(game, P1, Step.Untap);
        Assert.Equal(held, Tapped(game, foe));
    }

    [Fact]
    public void Stunning_Strike_on_a_blocker_leaves_the_attacker_blocked_and_unhurt()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 5, 5));
        Declare(game, mine);
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
        Way(game, "Stunning Strike", "{2}{U}", null);
        Assert.Equal((true, null), (Tapped(game, foe), game.State.Object(foe).Blocking));
        Strike(game);
        Assert.Equal(("20:20", Zone.Battlefield), (Lives(game), In(game, mine)));
    }

    [Fact]
    public void Melee_is_cast_only_in_combat_on_your_turn_before_blockers_are_declared_and_in_a_later_combat_too()
    {
        var game = Start();
        var it = Held(game, "Melee");
        var (mine, foe) = (Mine(game), Foe(game));
        bool Now() => For(game, it, "{4}{R}");
        Assert.False(Now());
        Combat(game, Step.BeginCombat, [mine]);
        Assert.True(Now());
        Assert.False(For(game, it, "{3}{R}"));
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.True(Now());
        Combat(game, Step.DeclareBlockers, []);
        Assert.False(Now());
        Strike(game);
        Go(game, Step.Main2);
        Assert.False(Now());
        Go(game, Step.BeginCombat);
        Assert.True(Now());
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Combat(game, Step.BeginCombat, [foe]);
        Assert.False(Now());
        Combat(game, Step.DeclareAttackers, [foe]);
        Assert.False(Now());
    }

    [Fact]
    public void Melee_lets_you_choose_the_blocks_of_this_combat_and_takes_the_unblocked_out_of_it_but_not_of_the_next()
    {
        var game = Start();
        var (big, small, foe, flyer) = (Mine(game, 4, 4, "Big"), Mine(game, 1, 1, "Small"), Foe(game), Mine(game, 1, 1, "Flyer", keywords: "Flying"));
        Assert.Equal("Big,Small,Flyer", Declare(game, big, small, flyer));
        As(game, "Melee", "{4}{R}");
        Blocking(game, [(foe, big), (foe, flyer)], [(foe, small)]);
        Assert.Equal((big, null, "Big"), (game.State.Object(foe).Blocking, game.State.Object(small).Blocking, Attacking(game)));
        Assert.Equal((true, false, false), (Tapped(game, big), Tapped(game, small), Tapped(game, flyer)));
        Strike(game);
        Assert.Equal(("20:20", "Graveyard,Battlefield"), (Lives(game), Zones(game, foe, small)));
        var next = Foe(game, name: "Next");
        Go(game, Step.Main2);
        Assert.Equal("Small", Declare(game, small));
        Blocking(game, [(next, small)], []);
        Assert.Equal((null, "Small", true), (game.State.Object(next).Blocking, Attacking(game), Tapped(game, small)));
        Strike(game);
        Assert.Equal("20:19", Lives(game));
    }

    [Fact]
    public void Odric_Master_Tactician_lets_you_choose_the_blocks_of_the_combat_he_attacks_in_alone()
    {
        var game = Start();
        var odric = Put(game, "Odric, Master Tactician");
        ObjectId[] band = [Mine(game), Mine(game, name: "Two"), Mine(game, name: "Three")];
        var foe = Foe(game);
        Declare(game, [odric, .. band]);
        Blocking(game, [], [(foe, band[0])]);
        Assert.Null(game.State.Object(foe).Blocking);
        Strike(game);
        foreach (var id in band) game.Emit(new Untapped(id));
        Go(game, Step.Main2);
        Declare(game, band);
        Blocking(game, [], [(foe, band[0])]);
        Assert.Equal(band[0], game.State.Object(foe).Blocking);
    }

    [Fact]
    public void Melee_cannot_make_a_creature_block_what_it_may_not_or_an_attacker_be_blocked_against_your_wish()
    {
        var game = Start();
        var (flyer, big, foe) = (Mine(game, 1, 1, "Flyer", keywords: "Flying"), Mine(game, 4, 4, "Big"), Foe(game));
        Declare(game, flyer, big);
        As(game, "Melee", "{4}{R}");
        Blocking(game, [(foe, flyer)], [(foe, big)]);
        Assert.Equal((null, "", false, false), (game.State.Object(foe).Blocking, Attacking(game), Tapped(game, flyer), Tapped(game, big)));
        Strike(game);
        Assert.Equal("20:20", Lives(game));
    }

    [Theory]
    [InlineData("Forest Ox:3 Rune:1:Instant", "Ox", "Ox,Rune", "Ox")]
    [InlineData("Forest Ox:3 Rune:1:Instant", "Rune", "Ox,Rune", "Rune")]
    [InlineData("Forest Island", "Forest", null, "")]
    public void Thought_Knot_Seer_exiles_the_nonland_card_you_choose_and_gives_a_card_back_when_it_leaves(string held, string pick, string offered, string exiled)
    {
        var game = Start(new Do(pick), new Do("Forest"));
        foreach (var card in held.Split(' ').Select(x => x.Split(':')))
            Held(game, card.Length == 1 ? Named(card[0]) : Thing(card[0], $"{{{card[1]}}}", card.Length == 3 ? card[2] : "Creature"), P1);
        var it = Held(game, "Thought-Knot Seer");
        Assert.False(For(game, it, "{W}{U}{B}{R}{G}"));
        As(game, it, "{W}{U}{B}{1}");
        Assert.Equal(("4/4", exiled, held.Split(' ').Length - (exiled == "" ? 0 : 1)), (PT(game, it), ExileOf(game, P1), Hand(game, P1)));
        if (offered is not null) Assert.Equal(offered, Offer(game));
        Assert.Empty(ExileOf(game));
        var hands = (Hand(game), Hand(game, P1));
        game.MoveToZone(it, pick == "Ox" ? Zone.Graveyard : Zone.Exile);
        Settle(game);
        Assert.Equal((hands.Item1, hands.Item2 + 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Ant|Dog", "Ant", "Ant,Dog", "Bee,Cat")]
    [InlineData("Ant|Dog", "Bee", "Bee,Cat", "Ant,Dog")]
    [InlineData("Cat", "Cat", "Cat", "Ant,Bee,Dog")]
    [InlineData("none", "no cards", "", "Ant,Bee,Cat,Dog")]
    [InlineData("none", "Ant", "Ant,Bee,Cat,Dog", "")]
    public void Unesh_Criosphinx_Sovereign_has_the_opponent_make_two_piles_of_four_cards_and_you_pick(string apart, string pile, string hand, string grave)
    {
        var game = Start();
        Deck(game, "Ant:1 Bee:2 Cat:3 Dog:4 Eel:5");
        Say(game, "piles", apart, P1);
        Say(game, "pile", pile);
        var it = Way(game, "Unesh, Criosphinx Sovereign", "{4}{U}{U}", null);
        Assert.Equal((hand, grave, "Eel"), (HandOf(game), GraveOf(game), Topmost(game)));
        Assert.Equal(("4/4", true), (PT(game, it), Has(game, it, "Flying")));
    }

    [Fact]
    public void Unesh_Criosphinx_Sovereign_makes_your_Sphinxes_cheaper_and_sees_them_enter_but_not_theirs_or_other_creatures()
    {
        var game = Start();
        Put(game, "Unesh, Criosphinx Sovereign");
        game.CheckStateAndTriggers();
        Settle(game);
        var before = Library(game);
        var ox = Held(game, Body("Ox", cost: "{4}{U}{U}"));
        Assert.False(For(game, ox, "{2}{U}{U}"));
        Come(game, Body("Theirs", type: "Sphinx"), P1);
        Come(game, Body("Cow"));
        Assert.Equal(before, Library(game));
        Way(game, Body("Riddler", type: "Sphinx", cost: "{4}{U}{U}"), "{2}{U}{U}");
        Assert.Equal(before - 4, Library(game));
        var their = Held(game, Body("Foreigner", type: "Sphinx", cost: "{4}{U}{U}"), P1);
        Assert.False(For(game, their, "{3}{U}{U}", by: P1));
    }

    static ObjectId Way(Game game, CardDefinition card, string mana)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana)) Assert.False(For(game, id, less), $"castable for {less}");
        return As(game, id, mana);
    }

    static CardDefinition Doctor(string name, int size) => Body(name, size, size, keywords: "Flying") with { Subtypes = ["Time Lord", "Doctor"], Supertypes = ["Legendary"] };

    [Theory]
    [InlineData("Ace", "{R}{W}{U}", "5/5", true)]
    [InlineData("Bud", "{G}{W}{U}", "6/6", true)]
    [InlineData("", "{G}{W}{U}", "3/4", false)]
    public void The_Fourteenth_Doctor_buries_the_Doctors_of_fourteen_cards_and_may_be_one_of_them_with_haste(string wants, string mana, string size, bool copies)
    {
        var game = Start(new Do(wants, yes: copies, few: !copies));
        Grave(game, Doctor("Old", 9));
        Top(game, Doctor("Fifteenth", 8));
        for (var i = 0; i < 6; i++) Top(game, Body("Ox" + i));
        Top(game, Doctor("Ace", 5));
        for (var i = 6; i < 11; i++) Top(game, Body("Ox" + i));
        Top(game, Doctor("Bud", 6));
        Top(game, "Forest");
        var it = As(game, "The Fourteenth Doctor", mana);
        Assert.Equal(("Ace,Bud,Old", "Fifteenth"), (GraveOf(game), Topmost(game)));
        Assert.Equal("Forest,Ox0,Ox1,Ox10,Ox2,Ox3,Ox4,Ox5,Ox6,Ox7,Ox8,Ox9", Bottoms(game, 12));
        Assert.Equal((size, copies, copies), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Flying")));
        if (copies) Assert.Equal("Ace,Bud", Offer(game));
        Assert.Equal(copies ? "x" : "", Declare(game, it) == "" ? "" : "x");
        Turn(game, P1);
        Assert.Equal((size, false, copies), (PT(game, it), Has(game, it, "Haste"), Has(game, it, "Flying")));
    }

    [Fact]
    public void The_Fourteenth_Doctor_has_nobody_to_be_where_no_Doctor_was_revealed()
    {
        var game = Start(new Do("Old"));
        Grave(game, Doctor("Old", 9));
        var it = As(game, "The Fourteenth Doctor", "{R}{W}{U}");
        Assert.Equal(("3/4", false, "Old"), (PT(game, it), Has(game, it, "Haste"), GraveOf(game)));
    }

    [Fact]
    public void Raph_and_Mikey_bring_the_next_creature_of_the_library_along_attacking()
    {
        var game = Start();
        Put(game, "Brutal Hordechief");
        Deck(game, "Forest Rune:1:Sorcery Ox:3 Cow:4");
        var it = Held(game, "Raph & Mikey, Troublemakers");
        Assert.False(For(game, it, "{5}{R}{1}"));
        As(game, it, "{5}{R}{G}");
        Assert.Equal(("7/7", true, true), (PT(game, it), Has(game, it, "Trample"), Has(game, it, "Haste")));
        Combat(game, Step.BeginCombat, [it]);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal(("Ox,Raph & Mikey, Troublemakers", "Cow", "Forest,Rune", ""), (Attacking(game), Topmost(game), Bottoms(game, 2), HandOf(game)));
        Assert.True(Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Ox").Id));
        Assert.Equal("21:19", Lives(game));
        Blocks(game);
        Strike(game);
        Assert.Equal("21:10", Lives(game));
    }

    [Fact]
    public void The_Regalia_attacks_at_once_when_crewed_and_finds_a_land_each_time()
    {
        var game = Start();
        var bear = Mine(game, 1, 1);
        Deck(game, "Ox:3 Rune:1:Sorcery Island Cow:2");
        var it = Way(game, "The Regalia", "{4}", null);
        Assert.Equal((false, true), (Now(game, it).IsCreature, Has(game, it, "Haste")));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((true, "4/4"), (Tapped(game, bear), PT(game, it)));
        Assert.Equal("The Regalia", Declare(game, it));
        var land = game.State.Battlefield.Single(x => x.Card.Name == "Island");
        Assert.Equal((true, P0, "Cow", "Ox,Rune"), (land.Tapped, land.Controller, Topmost(game), Bottoms(game, 2)));
        Blocks(game);
        Strike(game);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Clifftop_Lookout_finds_a_land()
    {
        var game = Start();
        Deck(game, "Ox:3 Rune:1:Sorcery Island Cow:2");
        var it = Play(game, "Clifftop Lookout", "{2}{G}");
        Assert.Equal(("1/2", true), (PT(game, it), Has(game, it, "Reach")));
        Assert.Equal(("Clifftop Lookout,Island", "Cow", "Ox,Rune", "", ""), (Board(game), Topmost(game), Bottoms(game, 2), HandOf(game), GraveOf(game)));
        Assert.True(Tapped(game, game.State.Battlefield.Single(x => x.Card.Name == "Island").Id));
    }

    [Fact]
    public void Clifftop_Lookout_without_a_land_in_the_library_leaves_it_whole()
    {
        var game = Start();
        Only(game, "Ox:3 Rune:1:Sorcery Cow:2");
        Play(game, "Clifftop Lookout", "{2}{G}");
        Assert.Equal(("Clifftop Lookout", "Cow,Ox,Rune"), (Board(game), Bottoms(game, 3)));
    }

    [Fact]
    public void Tom_Bombadil_is_safe_with_four_lore_counters_and_finds_a_Saga_once_a_turn_when_one_of_yours_ends()
    {
        var game = Start();
        var it = Way(game, "Tom Bombadil", "{W}{U}{B}{R}{G}", null);
        Deck(game, "Ox:3");
        Top(game, "Song of Freyalise");
        Top(game, "Triumph of Gerrard");
        Deck(game, "Cow:2 Rune:1:Sorcery");
        var (one, two, theirs) = (Enter(game, "History of Benalia"), Enter(game, "History of Benalia"), Enter(game, "History of Benalia", P1));
        Count(game, one, "lore", 1);
        Assert.Equal((false, false, "4/4"), (Has(game, it, "Hexproof"), Has(game, it, "Indestructible"), PT(game, it)));
        Count(game, two, "lore", 1);
        Assert.Equal((true, true), (Has(game, it, "Hexproof"), Has(game, it, "Indestructible")));
        Count(game, theirs, "lore", 2);
        Assert.Equal(("Cow", Zone.Graveyard), (Topmost(game), In(game, theirs)));
        Count(game, one, "lore", 1);
        Assert.Equal((1, "Song of Freyalise", "Cow,Rune", Zone.Graveyard), (On(game, "Triumph of Gerrard"), Topmost(game), Bottoms(game, 2), In(game, one)));
        var triumph = game.State.Battlefield.Single(x => x.Card.Name == "Triumph of Gerrard").Id;
        Assert.Equal((1, false), (Counters(game, triumph, "lore"), Has(game, it, "Hexproof")));
        Count(game, two, "lore", 1);
        Assert.Equal((Zone.Graveyard, "Song of Freyalise"), (In(game, two), Topmost(game)));
        Turn(game, P1);
        Count(game, triumph, "lore", 2);
        Assert.Equal((1, "Ox"), (On(game, "Song of Freyalise"), Topmost(game)));
    }

    [Fact]
    public void Tom_Bombadil_brought_by_a_last_chapter_sees_it_resolve()
    {
        var game = Start(new Do("Tom Bombadil"));
        var tom = Grave(game, "Tom Bombadil");
        Top(game, "History of Benalia");
        var saga = Enter(game, "The Eldest Reborn");
        Count(game, saga, "lore", 2);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, 1), (In(game, tom), In(game, saga), On(game, "History of Benalia")));
    }

    [Fact]
    public void Esika_God_of_the_Tree_gives_your_other_legendary_creatures_vigilance_and_mana_of_any_color()
    {
        var game = Start();
        CardDefinition Hero(string name) => Body(name) with { Supertypes = ["Legendary"] };
        var (hero, plain, relic, rival) = (Put(game, Hero("Hero"), P0), Mine(game), Put(game, Thing("Relic", "{2}", "Artifact") with { Supertypes = ["Legendary"] }, P0), Put(game, Hero("Rival"), P1));
        Assert.Equal("", TapsFor(game, hero));
        var it = Play(game, "Esika, God of the Tree // The Prismatic Bridge", "{1}{G}{G}");
        Assert.Equal(("1/4", true, "BGRUW"), (PT(game, it), Has(game, it, "Vigilance"), TapsFor(game, it)));
        Assert.Equal((true, false, false, false), (Has(game, hero, "Vigilance"), Has(game, plain, "Vigilance"), Has(game, relic, "Vigilance"), Has(game, rival, "Vigilance")));
        Assert.Equal(("BGRUW", "", "", ""), (TapsFor(game, hero), TapsFor(game, plain), TapsFor(game, relic), TapsFor(game, rival)));
        Dies(game, it);
        Assert.Equal((false, ""), (Has(game, hero, "Vigilance"), TapsFor(game, hero)));
    }

    [Fact]
    public void The_Prismatic_Bridge_of_Esika_brings_a_creature_or_planeswalker_each_upkeep_of_yours()
    {
        var game = Start();
        Top(game, "Jace Beleren");
        Deck(game, "Forest Rune:2:Enchantment Ox:3 Island");
        var it = Back(game, "Esika, God of the Tree // The Prismatic Bridge", "{W}{U}{B}{R}{G}");
        Assert.Equal("Black Blue Green Red White Enchantment", string.Join(" ", Looks(game, it).Split(' ').Order().Where(x => x != "Enchantment")) + " Enchantment");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Forest", Topmost(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, "Island", "Forest,Rune", 0), (On(game, "Ox"), Topmost(game), Bottoms(game, 2), Hand(game)));
        Begin(game, Step.Upkeep);
        var jace = game.State.Battlefield.Single(x => x.Card.Name == "Jace Beleren");
        Assert.Equal((3, P0, "Forest,Island,Rune"), (jace.CountersOf("loyalty"), jace.Controller, Bottoms(game, 3)));
    }

    [Theory]
    [InlineData("Halvar, God of Battle // Sword of the Realms", "4/4", "Forest")]
    [InlineData("", "", "Forest,Forest")]
    public void The_Prismatic_Bridge_of_Esika_puts_a_card_with_two_faces_front_up_and_keeps_a_library_without_creatures(string found, string size, string left)
    {
        var game = Start();
        Only(game, "Forest Forest");
        if (found != "")
        {
            Only(game, "Forest");
            Top(game, found);
        }
        Back(game, "Esika, God of the Tree // The Prismatic Bridge", "{W}{U}{B}{R}{G}");
        Begin(game, Step.Upkeep);
        Assert.Equal((size, left), (string.Join(",", game.State.Battlefield.Where(x => Now(game, x.Id).IsCreature).Select(x => PT(game, x.Id))), Bottoms(game, 9)));
    }

    [Fact]
    public void Construct_a_Cosmic_Cube_makes_a_Villain_and_a_plan_with_the_second_card_of_each_turn()
    {
        var game = Start();
        var it = Play(game, "Construct a Cosmic Cube", "{2}{B}");
        Draws(game, 2, P1);
        Draws(game, 1);
        Assert.Equal((0, ""), (Counters(game, it, "plan"), Made(game)));
        Draws(game, 1);
        Assert.Equal((1, "2/1 Black Creature Villain"), (Counters(game, it, "plan"), Made(game)));
        Assert.True(Has(game, Tokens(game).Single().Id, "Menace"));
        Draws(game, 3);
        Assert.Equal(1, Counters(game, it, "plan"));
        Turn(game, P1);
        Draws(game, 2);
        Assert.Equal((2, 2, ""), (Counters(game, it, "plan"), Tokens(game).Count, Made(game, P1)));
    }

    [Fact]
    public void Construct_a_Cosmic_Cube_is_done_with_the_seventh_plan_counter_and_gives_you_their_next_turn()
    {
        var game = Start();
        var it = Enter(game, "Construct a Cosmic Cube");
        Count(game, it, "plan", 5);
        Draws(game, 2);
        Assert.Equal((6, Zone.Battlefield), (Counters(game, it, "plan"), In(game, it)));
        Turn(game, P1);
        Assert.Equal(P1, game.State.DecidingFor(P1));
        Turn(game, P0);
        Draws(game, 2);
        Assert.Equal((Zone.Graveyard, P1), (In(game, it), game.State.DecidingFor(P1)));
        var foe = Foe(game);
        Turn(game, P1);
        Assert.Equal((P0, P0), (game.State.DecidingFor(P1), game.State.DecidingFor(P0)));
        Of(game).Rest.Attacking = [foe];
        Of(game, P1).Rest.Attacking = [];
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.BeginCombat]);
        typeof(Game).GetMethod("BeginStep", Hidden).Invoke(game, [Step.DeclareAttackers]);
        Assert.Equal("Foe", Attacking(game));
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal(P1, game.State.DecidingFor(P1));
    }

    [Theory]
    [InlineData(5, 1, "Battlefield")]
    [InlineData(5, 3, "Graveyard")]
    [InlineData(7, 0, "Graveyard")]
    public void Construct_a_Cosmic_Cube_goes_whenever_the_seventh_counter_is_among_those_put_on_it(int first, int then, string zone)
    {
        var game = Start();
        var it = Enter(game, "Construct a Cosmic Cube");
        Count(game, it, "plan", first);
        if (then > 0) Count(game, it, "plan", then);
        Assert.Equal(zone, In(game, it).ToString());
        Turn(game, P1);
        Assert.Equal(zone == "Graveyard" ? P0 : P1, game.State.DecidingFor(P1));
    }

    [Theory]
    [InlineData("P1|Ant|Bee|Cat", 3, "Dog")]
    [InlineData("P1|Ant", 1, "Bee,Cat,Dog")]
    [InlineData("P1|none", 0, "Ant,Bee,Cat,Dog")]
    public void Gaeas_Blessing_shuffles_up_to_three_cards_of_a_player_away_and_draws(string wants, int count, string left)
    {
        var game = Start(new Do(wants, few: true));
        foreach (var name in new[] { "Ant", "Bee", "Cat", "Dog" }) Grave(game, Body(name), P1);
        Grave(game, Body("Mine"));
        if (count == 0) Say(game, "card", "");
        Play(game, "Gaea's Blessing", "{1}{G}");
        Assert.Equal((left, 40 + count, 1, 39, "Gaea's Blessing,Mine"), (GraveOf(game, P1), Library(game, P1), Hand(game), Library(game), GraveOf(game)));
        Assert.Equal((true, false), (Shuffled(game, P1), Shuffled(game)));
    }

    [Fact]
    public void Gaeas_Blessing_milled_takes_the_whole_graveyard_back_into_the_library_and_only_from_there()
    {
        var game = Start(new Do("P0"));
        Grave(game, Body("Old"));
        var theirs = Grave(game, Body("Theirs"), P1);
        var discarded = Held(game, "Gaea's Blessing");
        game.Discard(P0, discarded);
        Settle(game);
        Assert.Equal("Gaea's Blessing,Old", GraveOf(game));
        var it = Top(game, "Gaea's Blessing");
        Deck(game, "Ant:1 Bee:2");
        var before = Library(game);
        Play(game, "Tome Scour", "{U}");
        Assert.Equal(("", Zone.Library, before + 3, Zone.Graveyard), (GraveOf(game), In(game, it), Library(game), In(game, theirs)));
        Assert.True(Shuffled(game));
    }

    [Fact]
    public void Fblthp_the_Lost_draws_one_card_from_the_hand_and_two_when_cast_or_put_from_the_library()
    {
        var game = Start();
        Play(game, "Fblthp, the Lost", "{1}{U}");
        Assert.Equal(1, Hand(game));
        game = Start();
        Put(game, "Future Sight");
        As(game, Top(game, "Fblthp, the Lost"), "{1}{U}");
        Assert.Equal((1, 2), (On(game, "Fblthp, the Lost"), Hand(game)));
        game = Start(new Do("Fblthp, the Lost"));
        Top(game, "Fblthp, the Lost");
        As(game, "Collected Company", "{3}{G}");
        Assert.Equal((1, 2), (On(game, "Fblthp, the Lost"), Hand(game)));
    }

    [Fact]
    public void Fblthp_the_Lost_gets_lost_in_his_owners_library_when_a_spell_targets_him_but_not_for_an_ability()
    {
        var game = Start(new Do("Fblthp, the Lost"));
        var it = Put(game, "Fblthp, the Lost", P1);
        As(game, Named("Insurrection"), "{5}{R}{R}{R}");
        Assert.Equal(P0, game.State.Object(it).Controller);
        var icy = Put(game, "Icy Manipulator");
        Pay(game, icy, "{1}{T}");
        Assert.Equal((Zone.Battlefield, true), (In(game, it), Tapped(game, it)));
        As(game, "Giant Growth", "{G}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Library, true, 1), (In(game, it), game.State.Player(P1).Library.Contains(it), game.State.Stack.Count));
        Assert.True(Shuffled(game, P1));
        Settle(game);
        Assert.Equal((Zone.Library, "Giant Growth,Insurrection"), (In(game, it), GraveOf(game)));
    }

    [Fact]
    public void Dread_destroys_each_creature_that_hurts_you_and_only_black_or_artifact_creatures_block_it()
    {
        var game = Start();
        var it = Play(game, "Dread", "{3}{B}{B}{B}");
        Assert.Equal(("6/6", true), (PT(game, it), Has(game, it, "Fear")));
        var (foe, mine, other, idol) = (Foe(game, 3, 9), Mine(game), Foe(game, 9, 9, "Other"), Stone(game, P1));
        Hit(game, foe, P0, 3);
        Hit(game, mine, P0, 1, false);
        Hit(game, idol, P0, 1, false);
        Hit(game, other, P1, 1, false);
        Hit(game, other, mine, 1);
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", "15:19"), (Zones(game, foe, mine, other, idol), Lives(game)));
        var (black, golem) = (Foe(game, 1, 1, "Black", cost: "{B}"), Put(game, Golem(), P1));
        Declare(game, it);
        Assert.Equal("Black,Golem", string.Join(",", Blocks(game, (other, it), (black, it), (golem, it)).Split(',').Order()));
    }

    [Theory]
    [InlineData("battlefield")]
    [InlineData("library")]
    [InlineData("hand")]
    public void Dread_goes_back_into_its_owners_library_from_any_graveyard_trip(string from)
    {
        var game = Start(new Do("P1"));
        Grave(game, Body("Old"), P1);
        var it = from == "library" ? Top(game, "Dread", P1) : Put(game, "Dread", P1, from == "hand" ? Zone.Hand : Zone.Battlefield);
        if (from == "library") Play(game, "Tome Scour", "{U}");
        else if (from == "hand") { game.Discard(P1, it); Settle(game); }
        else Dies(game, it);
        Assert.Equal((Zone.Library, true, true, Zone.Library), (In(game, it), game.State.Player(P1).Library.Contains(it), Shuffled(game, P1), In(game, it)));
        Assert.Contains("Old", GraveOf(game, P1));
    }

    [Fact]
    public void Torrent_Elemental_taps_every_creature_of_the_defender_as_it_attacks()
    {
        var game = Start();
        var (foe, flyer, mine, stone) = (Foe(game), Foe(game, 9, 9, "Bird", keywords: "Flying"), Mine(game), Stone(game, P1));
        var it = Play(game, "Torrent Elemental", "{4}{U}");
        Assert.Equal(("3/5", true), (PT(game, it), Has(game, it, "Flying")));
        Declare(game, it);
        Assert.Equal((true, true, false, false), (Tapped(game, foe), Tapped(game, flyer), Tapped(game, mine), Tapped(game, stone)));
        Assert.Equal("", Blocks(game, (flyer, it)));
        Strike(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Torrent_Elemental_comes_back_tapped_from_exile_in_a_main_phase_of_yours()
    {
        var game = Start();
        var it = Put(game, "Torrent Elemental", P0, Zone.Exile);
        OnlyAsASorcery(game, it, "{3}{B}{G}");
        Pay(game, it, "{3}{B}{G}");
        Assert.Equal((Zone.Battlefield, true, P0), (In(game, it), Tapped(game, it), game.State.Object(it).Controller));
        foreach (var zone in new[] { Zone.Graveyard, Zone.Hand, Zone.Battlefield })
            Assert.False(Offered(game, Put(game, "Torrent Elemental", P0, zone), "{3}{B}{G}"));
    }

    const string Blitzwing = "Blitzwing, Cruel Tormentor // Blitzwing, Adaptive Assailant";

    [Theory]
    [InlineData(3, 14, "6/5", false)]
    [InlineData(0, 20, "3/5", true)]
    public void Blitzwing_Cruel_Tormentor_doubles_the_loss_of_the_turn_at_your_end_step_or_converts(int lost, int life, string size, bool turned)
    {
        var game = Start();
        var it = Play(game, Blitzwing, "{5}{B}");
        Assert.Equal("6/5 Black Artifact Creature Robot", Looks(game, it));
        game.ChangeLife(P0, -5, "test");
        if (lost > 0)
        {
            game.ChangeLife(P1, -lost, "test");
            game.ChangeLife(P1, 0, "test");
        }
        Turn(game, P1, Step.End);
        Assert.Equal((20 - lost, "6/5"), (Life(game, P1), PT(game, it)));
        Turn(game, P0);
        if (lost > 0) game.ChangeLife(P1, -lost, "test");
        Go(game, Step.End);
        Assert.Equal((life - lost, size, turned ? "Blitzwing, Adaptive Assailant" : Blitzwing), (Life(game, P1), PT(game, it), game.State.Object(it).Card.Name));
    }

    [Fact]
    public void Blitzwing_Adaptive_Assailant_cast_converted_gains_one_ability_in_combat_and_converts_as_it_hits()
    {
        var game = Start();
        var it = Way(game, Blitzwing, "{3}{B}", Game.AlternativeName(Game.ConvertedCast));
        Assert.Equal("3/5 Black Artifact Creature Vehicle", Looks(game, it));
        Turn(game, P1);
        Assert.Equal("Black Artifact Vehicle", Looks(game, it));
        Turn(game, P0);
        Assert.Equal((false, false), (Has(game, it, "Flying"), Has(game, it, "Indestructible")));
        var wall = Foe(game, 0, 9);
        Combat(game, Step.BeginCombat, [it]);
        Assert.True(Has(game, it, "Flying") ^ Has(game, it, "Indestructible"));
        Combat(game, Step.DeclareAttackers, [it]);
        game.Emit(new Tapped(wall));
        Blocks(game);
        Strike(game);
        Assert.Equal((17, "6/5", Blitzwing, Zone.Battlefield), (Life(game, P1), PT(game, it), game.State.Object(it).Card.Name, In(game, it)));
        Assert.True(Has(game, it, "Flying") ^ Has(game, it, "Indestructible"));
        Turn(game, P1);
        Assert.Equal((false, false), (Has(game, it, "Flying"), Has(game, it, "Indestructible")));
    }

    [Fact]
    public void Blitzwing_Adaptive_Assailant_does_not_convert_for_damage_to_a_blocker_or_outside_combat()
    {
        var game = Start();
        var it = Way(game, Blitzwing, "{3}{B}", Game.AlternativeName(Game.ConvertedCast));
        Hit(game, it, P1, 2, false);
        var foe = Foe(game, 0, 9, keywords: "Reach");
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
        Strike(game);
        Assert.Equal((18, 3, "3/5"), (Life(game, P1), game.State.Object(foe).Damage, PT(game, it)));
    }

    [Theory]
    [InlineData(3, true, "Battlefield", 1)]
    [InlineData(3, false, "Graveyard", 3)]
    [InlineData(1, true, "Graveyard", 1)]
    public void Psychic_Allergy_is_destroyed_in_your_upkeep_unless_two_Islands_go(int islands, bool yes, string zone, int left)
    {
        var game = Start(new Do("Island", yes: yes, says: "Green"));
        var it = Play(game, "Psychic Allergy", "{3}{U}{U}");
        for (var i = 0; i < islands; i++) Put(game, "Island");
        Put(game, "Forest");
        Put(game, "Island", P1);
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, left, 1, 1), (In(game, it).ToString(), On(game, "Island"), On(game, "Forest"), On(game, "Island", P1)));
    }

    [Fact]
    public void Psychic_Allergy_hurts_the_opponent_for_nontoken_permanents_of_the_color()
    {
        var game = Start(new Do(says: "Green"));
        Play(game, "Psychic Allergy", "{3}{U}{U}");
        Foe(game);
        Charm(game, P1, cost: "{G}");
        Charm(game, P1, "Blue", "{U}");
        Token(game, P1, cost: "{G}");
        Put(game, "Forest", P1);
        Mine(game);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("20:18", Lives(game));
    }

    const string Norn = "Elesh Norn // The Argent Etchings";

    [Theory]
    [InlineData("", true, 18)]
    [InlineData("{1}", true, 20)]
    [InlineData("{1}", false, 18)]
    public void Elesh_Norn_taxes_the_opponent_for_each_damage_of_their_sources(string pool, bool pays, int life)
    {
        var game = Start(null, new Do(yes: pays));
        var (foe, mine) = (Foe(game), Mine(game, 2, 9));
        var it = Play(game, Norn, "{2}{W}{W}");
        Assert.Equal(("3/5", true), (PT(game, it), Has(game, it, "Vigilance")));
        Hit(game, mine, P0, 1, false);
        Hit(game, mine, it, 1);
        Hit(game, mine, foe, 1);
        Hit(game, foe, foe, 0);
        Assert.Equal("19:20", Lives(game));
        Pool(game, pool, P1);
        Hit(game, foe, P0, 1);
        Assert.Equal((18, life), (Life(game), Life(game, P1)));
        Pool(game, pool, P1);
        Hit(game, foe, mine, 1);
        Assert.Equal(20 - 2 * (20 - life), Life(game, P1));
        Assert.Equal(0, game.State.Player(P1).Pool.Total * (pays ? 1 : 0));
    }

    [Fact]
    public void Elesh_Norn_asks_once_for_each_permanent_hurt()
    {
        var game = Start(null, new Do());
        Enter(game, Norn);
        Mine(game, 2, 9);
        Foe(game, 2, 9);
        Turn(game, P1);
        var burn = Held(game, "Pyroclasm", P1);
        As(game, burn, "{1}{R}{1}", by: P1, left: 1);
        Assert.Equal(("20:18", 0), (Lives(game), game.State.Player(P1).Pool.Total));
    }

    [Fact]
    public void Elesh_Norn_leaves_for_three_other_creatures_and_tells_The_Argent_Etchings()
    {
        var game = Start(new Do("Ant|Bee|Cat"));
        var it = Put(game, Norn);
        ObjectId[] fodder = [Put(game, Body("Ant"), P0), Put(game, Body("Bee"), P0)];
        Foe(game);
        Assert.False(Offered(game, it, "{2}{W}"));
        fodder = [.. fodder, Put(game, Body("Cat"), P0)];
        var (dog, foe, golem, charm, land) = (Put(game, Body("Dog", 1, 1), P0), Foe(game, 3, 3, "Foe2"), Put(game, Golem(), P1), Charm(game, P1), Put(game, "Forest", P1));
        OnlyAsASorcery(game, it, "{2}{W}");
        Pay(game, it, "{2}{W}");
        Assert.Equal(("Graveyard,Graveyard,Graveyard,Battlefield", "The Argent Etchings", 1), (Zones(game, [.. fodder, dog]), game.State.Object(it).Card.Name, Counters(game, it, "lore")));
        Assert.Equal(string.Join(", ", Enumerable.Repeat("2/2 Colorless Artifact Creature Phyrexian", 5)), Made(game));
        Turn(game, P1);
        Turn(game, P0);
        Count(game, it, "lore", 1);
        var token = Tokens(game)[0].Id;
        Assert.Equal(("3/3", true, "2/2", true, "3/3", false), (PT(game, token), Has(game, token, "DoubleStrike"), PT(game, dog), Has(game, dog, "DoubleStrike"), PT(game, foe), Has(game, foe, "DoubleStrike")));
        Turn(game, P1);
        Assert.Equal(("2/2", false, "1/1"), (PT(game, token), Has(game, token, "DoubleStrike"), PT(game, dog)));
        Turn(game, P0);
        Count(game, it, "lore", 1);
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Graveyard,Battlefield", 5), (Zones(game, dog, foe, golem, charm, land), Tokens(game).Count));
        Assert.Equal(("3/5", Norn, Zone.Battlefield, 0), (PT(game, it), game.State.Object(it).Card.Name, In(game, it), Counters(game, it, "lore")));
    }

    [Theory]
    [InlineData("{U}{U}", true, false)]
    [InlineData("{U}{U}", false, true)]
    [InlineData("{U}{1}", true, true)]
    public void Vaporous_Djinn_phases_out_in_your_upkeep_unless_you_pay(string pool, bool pays, bool gone)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Vaporous Djinn", "{2}{U}{U}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Flying")));
        Pool(game, pool);
        Begin(game, Step.Upkeep, P1);
        Assert.False(game.State.Object(it).PhasedOut);
        Begin(game, Step.Upkeep);
        Assert.Equal((gone, gone && pays || !pays ? 2 : 0), (game.State.Object(it).PhasedOut, game.P0().Pool.Total));
        Turn(game, P1, Step.Untap);
        Assert.Equal(gone, game.State.Object(it).PhasedOut);
        Turn(game, P0, Step.Untap);
        Assert.Equal((false, Zone.Battlefield), (game.State.Object(it).PhasedOut, In(game, it)));
    }

    [Theory]
    [InlineData("Forest Forest Island Swamp", true, "Battlefield", 3)]
    [InlineData("Forest Forest Island", false, "Graveyard", 0)]
    [InlineData("Forest Island Coral", true, "Graveyard", 0)]
    public void Ovinomancer_stays_only_for_three_basic_lands_of_yours(string lands, bool yes, string zone, int back)
    {
        var game = Start(new Do("Forest|Island|Swamp", yes: yes));
        foreach (var land in lands.Split(' ')) Tire(game, Put(game, land == "Coral" ? Thing("Coral", "", "Land") : Named(land), P0));
        Put(game, "Plains", P1);
        var it = Play(game, "Ovinomancer", "{2}{U}");
        Assert.Equal((zone, back, back == 0 ? "" : "Forest,Forest,Island", 1), (In(game, it).ToString(), Hand(game), HandOf(game), On(game, "Plains", P1)));
    }

    [Fact]
    public void Ovinomancer_goes_home_to_make_a_Sheep_of_a_creature_that_cannot_regenerate()
    {
        var game = Start(new Do("Drudge Skeletons"), new Do());
        var foe = Put(game, "Drudge Skeletons", P1);
        for (var i = 0; i < 3; i++) Tire(game, Put(game, "Plains"));
        var it = Play(game, "Ovinomancer", "{2}{U}");
        Assert.Equal((Zone.Battlefield, 3, "0/1"), (In(game, it), Hand(game), PT(game, it)));
        Use(game, foe, by: P1);
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Hand, Zone.Graveyard, "0/1 Green Creature Sheep", ""), (In(game, it), In(game, foe), Made(game, P1), Made(game)));
    }

    [Fact]
    public void Ovinomancer_aimed_at_itself_makes_no_Sheep()
    {
        var game = Start(new Do("Ovinomancer"));
        var it = Put(game, "Ovinomancer");
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Hand, 0), (In(game, it), Tokens(game).Count));
    }

    [Theory]
    [InlineData(false, true, "Battlefield", "Hand")]
    [InlineData(false, false, "Graveyard", "Battlefield")]
    [InlineData(true, true, "Graveyard", "Battlefield")]
    public void Coral_Atoll_stays_only_for_an_untapped_Island(bool tapped, bool yes, string zone, string island)
    {
        var game = Start(new Do("Island", yes: yes));
        var land = Put(game, "Island");
        Put(game, "Island", P1);
        Put(game, "Forest");
        if (tapped) Tire(game, land);
        var it = PlayLand(game, "Coral Atoll");
        Assert.Equal((zone, island, 1, 1), (In(game, it).ToString(), In(game, land).ToString(), On(game, "Island", P1), On(game, "Forest")));
        if (zone != "Battlefield") return;
        Assert.True(Tapped(game, it));
        game.Emit(new Untapped(it));
        Assert.Equal("UC", Makes(game, it));
    }

    [Fact]
    public void Circling_Vultures_can_be_discarded_whenever_an_instant_could_be_cast()
    {
        var game = Start();
        var it = Held(game, "Circling Vultures");
        Turn(game, P1);
        Spare(game);
        Assert.Single(Abilities(game, it));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, 1, 0), (In(game, it), game.Log.OfType<Discarded>().Count(x => x.Player == P0), Hand(game)));
        Assert.Empty(Abilities(game, Put(game, "Circling Vultures")));
    }

    /// <summary>A spell of the other player's waits on the stack.</summary>
    static void Spare(Game game) => As(game, Trick(), "{1}", by: P1, settle: false);

    [Theory]
    [InlineData(true, "Battlefield", "High")]
    [InlineData(false, "Graveyard", "")]
    public void Circling_Vultures_stays_only_while_it_eats_the_top_creature_card_of_your_graveyard(bool yes, string zone, string eaten)
    {
        var game = Start(new Do("Low|High", yes: yes));
        foreach (var card in new[] { Body("Low"), Body("High"), Trick() }) Grave(game, card);
        Grave(game, Body("Theirs"), P1);
        var it = Play(game, "Circling Vultures", "{B}");
        Assert.Equal(("3/2", true), (PT(game, it), Has(game, it, "Flying")));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", ExileOf(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, eaten), (In(game, it).ToString(), ExileOf(game)));
        if (!yes) return;
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, "High,Low"), (In(game, it), ExileOf(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, "High,Low", "Theirs"), (In(game, it), ExileOf(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData(20, true, "Battlefield", 18)]
    [InlineData(20, false, "Graveyard", 20)]
    [InlineData(1, true, "Graveyard", 1)]
    public void Season_of_the_Witch_costs_two_life_each_upkeep_of_yours(int life, bool yes, string zone, int left)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Season of the Witch", "{B}{B}{B}");
        game.ChangeLife(P0, life - 20, "test");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((Zone.Battlefield, life), (In(game, it), Life(game)));
        Begin(game, Step.Upkeep);
        Assert.Equal((zone, left), (In(game, it).ToString(), Life(game)));
    }

    [Fact]
    public void Season_of_the_Witch_destroys_what_stayed_home_untapped_though_it_could_attack()
    {
        var game = Start();
        Enter(game, "Season of the Witch");
        var (idle, tired, guard, wall, foe) = (Mine(game, name: "Idle"), Mine(game, name: "Tired"), Mine(game, name: "Guard", keywords: "Vigilance"), Mine(game, 0, 9, "Wall", keywords: "Defender"), Foe(game));
        Tire(game, tired);
        var fresh = As(game, Body("Fresh", cost: "{1}"), "{1}");
        Assert.Equal("Guard", Declare(game, guard));
        Blocks(game);
        Strike(game);
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, idle, tired, guard, wall, foe, fresh));
        Turn(game, P1, Step.BeginCombat);
        Combat(game, Step.DeclareAttackers, []);
        Go(game, Step.EndCombat);
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield", Zones(game, foe, guard, wall, fresh));
    }

    static CardDefinition Snow(CardDefinition card) => card with { Supertypes = ["Snow"] };

    [Fact]
    public void Jorn_God_of_Winter_untaps_your_snow_permanents_as_he_attacks_himself_too()
    {
        var game = Start();
        var it = Play(game, "Jorn, God of Winter // Kaldring, the Rimestaff", "{2}{G}");
        ObjectId[] snow = [Put(game, "Snow-Covered Forest"), Put(game, Snow(Body("Yeti")), P0), Put(game, Snow(Thing("Ice", "{1}", "Artifact")), P0)];
        ObjectId[] rest = [Put(game, "Forest"), Mine(game), Put(game, Snow(Body("Theirs")), P1)];
        Tire(game, [.. snow, .. rest]);
        Assert.Equal(("3/3", "Jorn, God of Winter // Kaldring, the Rimestaff"), (PT(game, it), Declare(game, it)));
        Assert.All(snow.Append(it), x => Assert.False(Tapped(game, x)));
        Assert.All(rest, x => Assert.True(Tapped(game, x)));
    }

    [Fact]
    public void Kaldring_the_Rimestaff_of_Jorn_lets_you_play_a_snow_permanent_card_from_the_graveyard_this_turn_tapped()
    {
        var game = Start(new Do("Yeti"));
        var it = Back(game, "Jorn, God of Winter // Kaldring, the Rimestaff", "{1}{U}{B}");
        var (yeti, other, land) = (Grave(game, Snow(Body("Yeti", cost: "{1}{G}"))), Grave(game, Snow(Body("Yeti Two", cost: "{1}{G}"))), Grave(game, "Snow-Covered Forest"));
        Grave(game, Body("Plain"));
        Grave(game, Snow(Trick()));
        Grave(game, Snow(Body("Theirs")), P1);
        Pay(game, it, "{T}");
        Assert.Equal("Snow-Covered Forest,Yeti,Yeti Two", Offer(game));
        Assert.False(For(game, yeti, "{1}"));
        Assert.False(For(game, other, "{1}{G}"));
        As(game, yeti, "{1}{G}");
        Assert.Equal((Zone.Battlefield, true), (In(game, yeti), Tapped(game, yeti)));
        game.Emit(new Untapped(it));
        Of(game).Picks[""] = "Snow-Covered Forest";
        Pay(game, it, "{T}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, true), (In(game, land), Tapped(game, land)));
        game.Emit(new Untapped(it));
        Of(game).Picks[""] = "Yeti Two";
        Pay(game, it, "{T}");
        Assert.True(For(game, other, "{1}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, other, "{1}{G}"));
    }

    [Fact]
    public void Sting_the_Glinting_Dagger_readies_its_bearer_at_every_combat_and_strikes_first_against_Goblins_and_Orcs()
    {
        var game = Start(new Do("Mine"));
        var (mine, other, goblin) = (Mine(game), Mine(game, name: "Other"), Foe(game, 5, 3, "Gob", "Goblin"));
        var it = Way(game, "Sting, the Glinting Dagger", "{2}", null);
        Pay(game, it, "{2}");
        Assert.Equal((mine, "3/3", true, false), (game.State.Object(it).AttachedTo.Value, PT(game, mine), Has(game, mine, "Haste"), Has(game, mine, "FirstStrike")));
        Tire(game, mine, other);
        Go(game, Step.BeginCombat);
        Assert.Equal((false, true), (Tapped(game, mine), Tapped(game, other)));
        Combat(game, Step.DeclareAttackers, [mine]);
        Assert.False(Has(game, mine, "FirstStrike"));
        Assert.Equal("Gob", Blocks(game, (goblin, mine)));
        Assert.True(Has(game, mine, "FirstStrike"));
        Strike(game);
        Assert.Equal(("Graveyard,Battlefield", false), (Zones(game, goblin, mine), Has(game, mine, "FirstStrike")));
    }

    [Theory]
    [InlineData("Orc", "Battlefield,Graveyard")]
    [InlineData("Bear", "Graveyard,Graveyard")]
    public void Sting_the_Glinting_Dagger_readies_a_blocker_in_their_combat(string type, string zones)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Put(game, "Sting, the Glinting Dagger");
        Pay(game, it, "{2}");
        var foe = Foe(game, 5, 3, type: type);
        Turn(game, P1);
        Tire(game, mine);
        Declare(game, foe);
        Assert.False(Tapped(game, mine));
        Assert.Equal("Mine", Blocks(game, (mine, foe)));
        Strike(game);
        Assert.Equal(zones, Zones(game, mine, foe));
    }

    [Fact]
    public void Interface_Ace_untaps_once_each_turn_of_yours()
    {
        var game = Start();
        var it = Play(game, "Interface Ace", "{1}{W}");
        Assert.Equal("0/4 White Artifact Creature Pilot Robot", Looks(game, it));
        void Tap() { Tire(game, it); Settle(game); }
        Tap();
        Assert.False(Tapped(game, it));
        Tap();
        Assert.True(Tapped(game, it));
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Tap();
        Assert.True(Tapped(game, it));
        Turn(game, P0, Step.Untap);
        Assert.Equal("Interface Ace", Declare(game, it));
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("Smuggler's Copter")]
    [InlineData("Bridled Bighorn")]
    public void Interface_Ace_crews_and_saddles_with_its_toughness_and_is_ready_again(string ride)
    {
        var game = Start();
        var mount = Put(game, ride);
        var plain = Mine(game, 0, 9);
        Assert.Empty(Abilities(game, mount));
        game.MoveToZone(plain, Zone.Exile);
        var it = Play(game, "Interface Ace", "{1}{W}");
        game.Take(Abilities(game, mount).Single(), P0);
        Assert.True(Tapped(game, it));
        Settle(game);
        Assert.False(Tapped(game, it));
        Assert.Equal(ride, Declare(game, mount));
        Assert.Equal(ride == "Bridled Bighorn" ? 1 : 0, Tokens(game).Count);
    }
}
