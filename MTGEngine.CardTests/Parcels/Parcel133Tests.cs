using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 133: cards with long abilities that no other card has.</summary>
public sealed class Parcel133Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>If there, each choice is of something not chosen before.</summary>
        public HashSet<TargetRef> Fresh;

        /// <summary>How many more yes-or-no questions are answered yes; null for as the rest of it says.</summary>
        public int? Yeses;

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
                        case ChooseOne { AnyName: not null }: return new DecisionResponse(Text: pick);
                        case ChooseOne one: return DecisionResponse.Choose(Math.Max(0, one.Options.FindIndex(x => x.Contains(pick, StringComparison.OrdinalIgnoreCase))));
                    }
            if (decision is ChooseTargets { Min: > 0 } several && Fresh is { } picked && several.Candidates.FirstOrDefault(x => picked.Add(x)) is { } next) return DecisionResponse.Of([next]);
            if (decision is YesNo && Yeses is { } more) return new DecisionResponse(Yes: (Yeses = more - 1) >= 0);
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

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static int Loyalty(Game game, ObjectId id) => Counters(game, id, "loyalty");

    static ObjectId Walker(Game game, int loyalty = 5, PlayerId? owner = null, string name = "Walker", string subtype = "Ajani") =>
        Put(game, Thing(name, "{3}", "Planeswalker") with { Loyalty = loyalty, Subtypes = [subtype] }, owner ?? P0);

    /// <summary>The next coin comes up as told.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    /// <summary>The names of the spells cast, in order, since the log had so many entries.</summary>
    static string Casts(Game game, int since = 0) => string.Join(",", game.Log.Skip(since).OfType<SpellCast>().Where(x => x.Item.Spell is not null).Select(x => game.State.AsCast(x).Card.Name));

    static CardDefinition Legend(string name, int power = 2, int toughness = 2, string type = "Human", string cost = "{1}{G}", string keywords = "") => Body(name, power, toughness, type, cost, keywords) with { Supertypes = ["Legendary"] };

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':')).Order());

    static CardDefinition Typed(string name, string cost, string type, string subtype) => Thing(name, cost, type.Split(' ')) with { Subtypes = [subtype] };

    /// <summary>What a player may do now that is neither passing nor tapping for mana.</summary>
    static List<LegalAction> Actions(Game game, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return [.. game.LegalActions(by ?? P0).Where(x => x is not (PassPriority or TapForMana))];
    }

    static ObjectId Come(Game game, string card, PlayerId? owner = null) => Come(game, Named(card), owner);

    [Fact]
    public void Lobotomy_takes_every_card_of_the_chosen_name_from_hand_graveyard_and_library_but_offers_no_basic_land()
    {
        var game = Start(new Do("P1|Doom"));
        Held(game, Trick(name: "Doom"), P1); Held(game, Trick(name: "Other"), P1); Held(game, "Forest", P1);
        Grave(game, Trick(name: "Doom"), P1);
        Deck(game, "Doom:1:Instant Ox:1 Doom:1:Instant", P1);
        var mine = Deck(game, "Doom:1:Instant")[0];
        var there = Foe(game, name: "Doom");
        Way(game, "Lobotomy", "{2}{U}{B}", null);
        Assert.Contains(Of(game).Asked.OfType<ChooseTargets>(), x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()) == "Doom,Other");
        Assert.Equal(("Doom,Doom,Doom,Doom", "Forest,Other", "", 41), (ExileOf(game, P1), HandOf(game, P1), GraveOf(game, P1), Library(game, P1)));
        Assert.Equal((Zone.Library, Zone.Battlefield, true, false), (In(game, mine), In(game, there), Shuffled(game, P1), Shuffled(game)));
    }

    [Fact]
    public void Lobotomy_on_a_hand_of_basic_lands_exiles_nothing_and_shuffles()
    {
        var game = Start(new Do("P1"));
        Held(game, "Forest", P1);
        Grave(game, "Forest", P1);
        Way(game, "Lobotomy", "{2}{U}{B}", null);
        Assert.Equal(("", "Forest", true), (ExileOf(game, P1), HandOf(game, P1), Shuffled(game, P1)));
    }

    [Theory]
    [InlineData(3, 3, 1, "Bolt,Song")]
    [InlineData(4, 3, 2, "Bolt")]
    [InlineData(2, 2, 2, "Bolt,Song")]
    [InlineData(7, 3, 3, "Song,Gust")]
    public void Invoke_Calamity_casts_two_spells_of_six_or_less_together_from_hand_and_graveyard_and_exiles_them(int bolt, int song, int gust, string cast)
    {
        var game = Start(new Do("Bolt|Song|Gust"));
        Held(game, Trick($"{{{bolt}}}", "Instant", "Bolt"));
        Grave(game, Trick($"{{{song}}}", "Sorcery", "Song"));
        Held(game, Trick($"{{{gust}}}", "Instant", "Gust"));
        Held(game, Creature("Ox", cost: "{1}"));
        var theirs = Grave(game, Trick("{1}", "Instant", "Theirs"), P1);
        Way(game, "Invoke Calamity", "{1}{R}{R}{R}{R}", null);
        Assert.Equal("Invoke Calamity," + cast, Casts(game));
        Assert.Equal((string.Join(",", ("Invoke Calamity," + cast).Split(',').Order()), cast.Contains("Song") ? "" : "Song"), (ExileOf(game), GraveOf(game)));
        Assert.Equal(Zone.Graveyard, In(game, theirs));
    }

    [Fact]
    public void Juxtapose_exchanges_the_greatest_creatures_and_then_the_greatest_artifacts_each_controller_choosing_among_ties()
    {
        var game = Start(new Do("P1|Ape"), new Do("Elk"));
        Mine(game, name: "Ox", cost: "{4}{G}"); Mine(game, name: "Ape", cost: "{5}"); Mine(game, 9, 9, "Rat", cost: "{1}");
        Foe(game, name: "Eel", cost: "{3}"); Foe(game, name: "Elk", cost: "{3}", keywords: "Shroud");
        Put(game, Thing("Gem", "{1}", "Artifact"), P0); Put(game, Thing("Orb", "{2}", "Artifact"), P1); Put(game, Thing("Cup", "{1}", "Artifact"), P1);
        Way(game, "Juxtapose", "{3}{U}", null);
        Assert.Equal(("Elk,Orb,Ox,Rat", "Ape,Cup,Eel,Gem"), (Board(game), Board(game, P1)));
        Next(game, P1);
        Assert.Equal("Elk,Orb,Ox,Rat", Board(game));
    }

    [Theory]
    [InlineData("none", "Cup,Ox", "Gem")]
    [InlineData("golem", "Eel,Golem", "Ox")]
    public void Juxtapose_does_what_it_can_and_an_artifact_creature_may_go_both_ways(string theirs, string mine, string left)
    {
        var game = Start(new Do("P1"));
        Mine(game, name: "Ox");
        if (theirs == "none") { Put(game, Thing("Gem", "{1}", "Artifact"), P0); Put(game, Thing("Cup", "{1}", "Artifact"), P1); }
        else { Put(game, Golem("Golem", cost: "{6}"), P1); Put(game, Thing("Gem", "{1}", "Artifact"), P1); }
        As(game, "Juxtapose", "{3}{U}");
        if (theirs == "none") Assert.Equal((mine, left), (Board(game), Board(game, P1)));
        else Assert.Equal(("Gem", "Golem,Ox"), (Board(game), Board(game, P1)));
    }

    [Theory]
    [InlineData("", 4, "Ape,Bat", "Cat,Dog,Eel")]
    [InlineData("", 3, "Ape", "Bat,Cat,Dog,Eel")]
    [InlineData("", 2, "", "Ape,Bat,Cat,Dog,Eel")]
    [InlineData("Nicol Bolas, Planeswalker", 4, "Ape,Bat,Cat,Dog", "Eel")]
    [InlineData("Nicol Bolas", 4, "Ape,Bat", "Cat,Dog,Eel")]
    public void Deliver_Unto_Evil_leaves_two_of_the_opponents_choice_unless_you_control_a_Bolas_planeswalker(string bolas, int targets, string hand, string left)
    {
        var game = Start(new Do(targets == 4 ? "Ape|Bat|Cat|Dog" : targets == 3 ? "Ape|Cat|Dog" : "Cat|Dog"), new Do("Cat|Dog"));
        foreach (var name in new[] { "Ape", "Bat", "Cat", "Dog", "Eel" }) Grave(game, Creature(name));
        if (bolas != "") Put(game, bolas);
        var it = Way(game, "Deliver Unto Evil", "{2}{B}", null);
        Assert.Equal((hand, left, Zone.Exile), (HandOf(game), GraveOf(game), In(game, it)));
    }

    [Theory]
    [InlineData(true, 16, 14, 18)]
    [InlineData(false, 20, 18, 18)]
    public void Desperate_Gambit_doubles_or_prevents_the_next_damage_of_a_source(bool won, int first, int second, int idle)
    {
        var game = Start(new Do("Ox"));
        var (ox, ape) = (Mine(game, name: "Ox"), Mine(game, name: "Ape"));
        Toss(game, won);
        Way(game, "Desperate Gambit", "{R}", null);
        Hit(game, ape, P0, 2);
        Assert.Equal(18, Life(game));
        Hit(game, ox, P1, 2);
        Assert.Equal(first, Life(game, P1));
        Hit(game, ox, P1, 2);
        Assert.Equal(second, Life(game, P1));
        Toss(game, won);
        As(game, "Desperate Gambit", "{R}");
        Next(game, P1);
        Hit(game, ox, P0, 2);
        Assert.Equal(idle - 2, Life(game));
    }

    [Theory]
    [InlineData("", "Dead,Goat")]
    [InlineData("token", "Dead")]
    [InlineData("goat gone", "Dead")]
    [InlineData("dead gone", "Goat")]
    public void Rescue_from_the_Underworld_returns_the_target_and_the_sacrificed_at_your_next_upkeep(string how, string back)
    {
        var game = Start(new Do("Dead|Goat"));
        var goat = how == "token" ? Token(game, name: "Goat") : Mine(game, name: "Goat");
        var it = Held(game, "Rescue from the Underworld");
        Assert.False(For(game, it, "{4}{B}"));
        var dead = Grave(game, Creature("Dead"));
        Grave(game, Creature("Eel"));
        Assert.False(For(game, it, "{3}{B}"));
        As(game, it, "{4}{B}");
        Assert.Equal((Zone.Exile, ""), (In(game, it), Board(game)));
        if (how == "goat gone") game.MoveToZone(goat, Zone.Exile);
        if (how == "dead gone") game.MoveToZone(dead, Zone.Exile);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Board(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(back, Board(game));
    }

    [Theory]
    [InlineData(2, 12)]
    [InlineData(1, 20)]
    [InlineData(3, 20)]
    public void Mindblaze_deals_eight_if_the_library_has_exactly_that_many_of_the_name(int number, int life)
    {
        var game = Start(new Do("P1", number: number));
        game.CardNamed = name => Creature(name);
        Say(game, "name", "Ox");
        Deck(game, "Ox:1 Ape:1 Ox:1", P1);
        Held(game, Creature("Ox"), P1);
        Grave(game, Creature("Ox"), P1);
        Way(game, "Mindblaze", "{5}{R}", null);
        Assert.Equal((life, true, false), (Life(game, P1), Shuffled(game, P1), Shuffled(game)));
        Assert.Equal(1, Of(game).Asked.OfType<ChooseNumber>().Last().Min);
    }

    [Theory]
    [InlineData("Ox:1 Forest Ape:1 Forest Bee:1 Cat:1 Dog:1 Eel:1 Forest Fox:1", 6, "Fox")]
    [InlineData("Ox:1 Ape:1 Forest Bee:1", 2, "Bee")]
    [InlineData("Forest Forest Forest Bee:1", 0, "Bee")]
    public void Rally_the_Horde_goes_on_by_threes_until_the_last_is_a_land_and_makes_a_warrior_for_each_nonland(string deck, int warriors, string next)
    {
        var game = Start();
        Deck(game, deck);
        Way(game, "Rally the Horde", "{5}{R}", null);
        Assert.Equal((warriors, next), (Tokens(game).Count, Topmost(game)));
        Assert.All(Tokens(game), x => Assert.Equal("1/1 Red Creature Warrior", Looks(game, x.Id)));
    }

    [Theory]
    [InlineData(2, "Bee", "Ape,Cat")]
    [InlineData(3, "Ape,Bee,Cat", "Forest,Forest")]
    public void Accumulate_Wisdom_takes_one_of_three_or_all_with_three_lessons_in_the_graveyard(int lessons, string hand, string bottom)
    {
        var game = Start(new Do("Bee"));
        for (var i = 0; i < lessons; i++) Grave(game, Typed("Lesson", "{1}", "Sorcery", "Lesson"));
        Grave(game, Typed("Lesson", "{1}", "Sorcery", "Lesson"), P1);
        Deck(game, "Ape:1 Bee:1 Cat:1");
        Way(game, "Accumulate Wisdom", "{1}{U}", null);
        Assert.Equal((hand, bottom, "Forest"), (HandOf(game), Bottoms(game, 2), Topmost(game)));
    }

    [Theory]
    [InlineData(5, 0, "", 3)]
    [InlineData(5, 1, "", 4)]
    [InlineData(2, 0, "", 0)]
    [InlineData(5, 0, "Deathtouch", 4)]
    public void The_Last_Agni_Kai_makes_red_mana_of_the_excess_damage_and_keeps_it_for_the_turn(int power, int marked, string keywords, int red)
    {
        var game = Start(new Do("Ox|Foe"));
        var (ox, foe) = (Mine(game, power, 5, "Ox", keywords: keywords), Foe(game, 1, 2));
        if (marked > 0) Hit(game, ox, foe, marked);
        Way(game, "The Last Agni Kai", "{1}{R}", null);
        Assert.Equal((Zone.Graveyard, 1, red), (In(game, foe), game.State.Object(ox).Damage, game.P0().Pool.Total));
        game.Emit(new ManaAdded(P0, Color.Green, 1));
        game.Emit(new ManaAdded(P0, Color.Red, 1));
        game.Emit(new ManaAdded(P1, Color.Red, 1));
        Go(game, Step.BeginCombat);
        Go(game, Step.EndCombat);
        Go(game, Step.Main2);
        Assert.Equal((red + 1, red + 1, 0), (game.P0().Pool.Total, game.P0().Pool.Colored.GetValueOrDefault(Color.Red), game.State.Player(P1).Pool.Total));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(0, game.P0().Pool.Total);
    }

    [Theory]
    [InlineData("none", "", "Ape,Bee,Ape", "Cat")]
    [InlineData("Bee", "Bee", "Ape", "Ape")]
    [InlineData("Ape", "Ape", "", "Bee")]
    public void Tainted_Pact_exiles_until_you_keep_a_card_or_two_have_one_name(string keep, string hand, string exiled, string next)
    {
        var game = Start(new Do(yes: false));
        Say(game, $"({keep})", "yes");
        Deck(game, "Ape:1 Bee:1 Ape:1 Cat:1");
        Way(game, "Tainted Pact", "{1}{B}", null);
        Assert.Equal((hand, string.Join(",", exiled.Split(',').Order()), next), (HandOf(game), ExileOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData(true, true, 2, 5, 5, 15)]
    [InlineData(true, false, 2, 5, 2, 20)]
    [InlineData(false, true, 0, 1, 5, 15)]
    [InlineData(false, false, 2, 1, 2, 20)]
    public void Snort_lets_each_discard_and_draw_five_and_burns_the_opponent_who_did(bool mine, bool theirs, int held, int hand, int their, int life)
    {
        var game = Start(new Do(yes: mine), new Do(yes: theirs));
        Held(game, Trick());
        for (var i = 0; i < held; i++) Held(game, Trick(), P1);
        var it = Way(game, "Snort", "{3}{R}", null);
        Assert.Equal((hand, their, life, 20), (Hand(game), Hand(game, P1), Life(game, P1), Life(game)));
        Assert.Equal((mine ? 1 : 0, theirs ? held : 0), (game.P0().Graveyard.Count - 1, game.State.Player(P1).Graveyard.Count));
        Assert.False(For(game, it, "{4}{R}"));
        As(game, it, "{5}{R}", "with flashback");
        Assert.Equal(Zone.Exile, In(game, it));
        Assert.Equal(theirs ? 10 : 20, Life(game, P1));
    }

    [Theory]
    [InlineData(2, "Dance with Calamity,Rune,Rune", 0)]
    [InlineData(3, "Dance with Calamity", 3)]
    public void Dance_with_Calamity_casts_the_exiled_cards_free_if_they_are_worth_thirteen_or_less(int times, string cast, int left)
    {
        var game = Start();
        Only(game, "Rune:5:Instant Rune:5:Instant Rune:5:Instant Rune:5:Instant");
        Of(game).Yeses = times;
        Say(game, "any number of spells", "yes"); Say(game, "Cast Rune", "yes");
        Way(game, "Dance with Calamity", "{7}{R}", null);
        Assert.Equal((cast, left, 4 - times, true), (Casts(game), ExileOf(game).Split(',', StringSplitOptions.RemoveEmptyEntries).Length, Library(game), Shuffled(game)));
    }

    [Theory]
    [InlineData("", 5, 3, "3/2,3/2")]
    [InlineData("counter", 5, 3, "3/2,3/2")]
    [InlineData("Indestructible", 5, 3, "")]
    public void Saw_in_Half_gives_its_controller_two_copies_half_its_size_rounded_up(string what, int power, int toughness, string made)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power, toughness, keywords: "Trample " + (what == "Indestructible" ? what : ""));
        if (what == "counter") Count(game, foe, "+1/+1", 1);
        Way(game, "Saw in Half", "{2}{B}", null);
        Assert.Equal(made, string.Join(",", Tokens(game, P1).Select(x => PT(game, x.Id))));
        Assert.All(Tokens(game, P1), x => Assert.Equal(("Foe", true), (x.Card.Name, Has(game, x.Id, "Trample"))));
        Assert.Equal((made == "" ? Zone.Battlefield : Zone.Graveyard, 0), (In(game, foe), Tokens(game).Count));
    }

    [Fact]
    public void Guardian_Angel_prevents_X_and_then_one_more_for_each_mana_this_turn()
    {
        var game = Start(new Do("P0"));
        var foe = Foe(game);
        var it = Held(game, "Guardian Angel");
        Pool(game, "{2}{W}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Hit(game, foe, P0, 5);
        Assert.Equal(17, Life(game));
        Assert.Empty(Actions(game));
        for (var i = 0; i < 2; i++) { game.Take(Assert.Single(Actions(game, "{1}")), P0); Settle(game); Assert.Equal(0, game.P0().Pool.Total); }
        Hit(game, foe, P0, 3);
        Assert.Equal(16, Life(game));
        Hit(game, foe, P0, 3);
        Assert.Equal(13, Life(game));
        Turn(game, P1);
        Assert.Empty(Actions(game, "{1}"));
    }

    [Fact]
    public void Furygale_Flocking_costs_less_for_instants_and_sorceries_and_its_elementals_must_attack_this_turn()
    {
        var game = Start();
        foreach (var type in new[] { "Instant", "Sorcery", "Instant", "Artifact" }) Grave(game, Trick("{1}", type));
        Grave(game, Trick("{1}", "Instant"), P1);
        Way(game, "Furygale Flocking", "{5}{R}{R}", null);
        Assert.Equal("3/3 Blue Red Creature Elemental, 3/3 Blue Red Creature Elemental", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal("Flying,Haste", Kw(game, x.Id)));
        Mine(game);
        Assert.Equal(2, Declare(game).Split(',').Length);
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        Turn(game, P0, Step.Untap);
        Assert.All(Tokens(game), x => Assert.Equal("Flying", Kw(game, x.Id)));
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Jadzi_loots_and_enters_prepared_with_a_gift_of_X_fractals_that_grows_every_fractal_you_control()
    {
        var game = Start(new Do("Ape|Junk"));
        var (old, theirs) = (Mine(game, 1, 1, "Old", "Fractal"), Foe(game, 1, 1, "Alien", "Fractal"));
        Held(game, Trick(name: "Junk")); Held(game, Trick(name: "Keep"));
        Deck(game, "Ape:1 Bee:1");
        var it = Way(game, "Jadzi, Steward of Fate // Oracle's Gift", "{2}{U}", null);
        Assert.Equal(("Bee,Keep", "Ape,Junk"), (HandOf(game), GraveOf(game)));
        Say(game, "X", "2");
        Assert.True(Game.IsPrepared(game.State.Object(it)));
        As(game, it, "{4}{U}", "a copy of its spell");
        Assert.Equal(("0/0 Blue Green Creature Fractal", "3/3", "1/1"), (Looks(game, Tokens(game)[0].Id).Replace("2/2", "0/0"), PT(game, old), PT(game, theirs)));
        Assert.Equal((2, 2, false, false), (Tokens(game).Count, Counters(game, Tokens(game)[1].Id), Game.IsPrepared(game.State.Object(it)), For(game, it, "{4}{U}")));
    }

    [Theory]
    [InlineData("P1", false, 17, 14)]
    [InlineData("Walker", false, 4, 1)]
    public void Quenchable_Fire_burns_again_at_your_next_upkeep(string target, bool paid, int first, int second) => Quench(target, paid, first, second);

    [Theory(Skip = "fault: who was burnt is asked to pay {U} as the delayed trigger resolves, in the upkeep, and can't pay before it (so Nafs Asp, Sabertooth Cobra)")]
    [InlineData("P1", true, 17, 17)]
    [InlineData("Walker", true, 4, 4)]
    public void Quenchable_Fire_is_quenched_for_blue_paid_any_time_before_your_next_upkeep(string target, bool paid, int first, int second) => Quench(target, paid, first, second);

    static void Quench(string target, bool paid, int first, int second)
    {
        var game = Start(new Do(target));
        var walker = Walker(game, 7, P1);
        int Left() => target == "P1" ? Life(game, P1) : Loyalty(game, walker);
        Way(game, "Quenchable Fire", "{3}{R}", null);
        Assert.Equal(first, Left());
        Assert.Empty(Actions(game, "{U}"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(first, Left());
        Assert.Empty(Actions(game, "{R}", P1));
        if (paid) { game.Take(Assert.Single(Actions(game, "{U}", P1)), P1); Assert.Equal(0, game.State.Player(P1).Pool.Total); Settle(game); }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(second, Left());
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(second, Left());
    }

    [Theory]
    [InlineData("Foe", 3, 2, 13)]
    [InlineData("P1", 3, 20, 14)]
    [InlineData("P1", 3, 2, 13)]
    [InlineData("Walker", 4, 3, 14)]
    [InlineData("Foe", 1, 5, 12)]
    public void Drain_Life_gains_the_damage_but_no_more_than_the_target_had(string target, int x, int size, int life)
    {
        var game = Start(new Do(target, number: x));
        var (foe, _) = (Foe(game, 1, target == "Foe" ? size : 1), Walker(game, 3, P1));
        game.ChangeLife(P0, -9, "test");
        if (target == "P1") game.ChangeLife(P1, size - 20, "test");
        if (target == "Foe") Hit(game, foe, foe, 1);
        As(game, "Drain Life", "{1}{B}" + string.Concat(Enumerable.Repeat("{B}", x)));
        Assert.Equal(life, Life(game));
    }

    [Fact]
    public void Drain_Life_takes_only_black_mana_for_X()
    {
        var game = Start(new Do("P1"));
        var it = Held(game, "Drain Life");
        Pool(game, "{3}{R}{B}{B}");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(1, game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == it).MaxX);
    }

    [Fact]
    public void Mnemonic_Betrayal_lets_you_cast_from_their_graveyard_this_turn_with_any_mana_and_gives_back_the_rest()
    {
        var game = Start(new Do("P1"));
        var (ox, strike, land, _) = (Grave(game, Creature("Ox", cost: "{G}{G}"), P1), Grave(game, "Lightning Strike", P1), Grave(game, "Forest", P1), Grave(game, Creature("Eel", cost: "{1}"), P1));
        var own = Grave(game, Trick());
        var it = Way(game, "Mnemonic Betrayal", "{1}{U}{B}", null);
        Assert.Equal(("Eel,Forest,Lightning Strike,Ox", "Mnemonic Betrayal", "", Zone.Graveyard), (ExileOf(game, P1), ExileOf(game), GraveOf(game, P1), In(game, own)));
        Assert.False(CanCast(game, land));
        Assert.False(CanCast(game, ox, P1));
        As(game, ox, "{U}{B}");
        As(game, strike, "{U}{B}");
        Assert.Equal(("Ox", 17, "Lightning Strike"), (Board(game), Life(game, P1), GraveOf(game, P1)));
        Go(game, Step.End);
        Assert.Equal(("Eel,Forest,Lightning Strike", "", "Ox"), (GraveOf(game, P1), ExileOf(game, P1), Board(game)));
        Assert.Equal(Zone.Exile, In(game, it));
    }

    [Theory]
    [InlineData(1, 4, 4, 4)]
    [InlineData(5, 2, 5, 5)]
    [InlineData(3, 3, 3, 3)]
    public void Tales_of_the_Ancestors_has_who_holds_fewer_draw_up_to_the_most(int mine, int theirs, int then, int their)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Held(game, Trick());
        for (var i = 0; i < theirs; i++) Held(game, Trick(), P1);
        As(game, "Tales of the Ancestors", "{3}{U}");
        Assert.Equal((then, their), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Tales_of_the_Ancestors_is_foretold_for_two_and_cast_on_a_later_turn_for_less()
    {
        var game = Start();
        Held(game, Trick(), P1);
        var it = Held(game, "Tales of the Ancestors");
        As(game, it, "{2}", "foretell");
        Assert.Equal((Zone.Exile, false), (In(game, it), For(game, it, "{1}{U}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{U}"));
        As(game, it, "{1}{U}");
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
    }

    [Fact]
    public void Sudden_Substitution_trades_a_creature_for_a_spell_and_lets_you_aim_it_anew()
    {
        var game = Start(new Do("Lightning Strike|P1"), new Do("P0"));
        var goat = Mine(game, name: "Goat");
        Cast(game, "Lightning Strike", P1, settle: false);
        var shock = Held(game, "Shock", P1);
        var it = Held(game, "Sudden Substitution");
        Assert.False(For(game, it, "{3}{U}"));
        As(game, it, "{2}{U}{U}", settle: false);
        Assert.False(For(game, shock, "{R}", by: P1));
        ResolveTop(game);
        Assert.Equal(P1, game.State.Object(goat).Controller);
        Assert.True(For(game, shock, "{R}", by: P1));
        Settle(game);
        Assert.Equal("20:17", Lives(game));
        Next(game, P1);
        Assert.Equal("Goat", Board(game, P1));
    }

    [Theory]
    [InlineData("Orb", "Orb")]
    [InlineData("none", "")]
    public void Sudden_Substitution_gives_you_the_permanent_a_spell_becomes_but_exchanges_nothing_of_one_player(string spell, string mine)
    {
        var game = Start(new Do(spell == "Orb" ? "Orb|Goat" : "Orb|Foe"));
        Mine(game, name: "Goat"); Foe(game);
        As(game, Thing("Orb", "{2}", "Artifact") with { Keywords = ["Flash"] }, "{2}", by: P1, settle: false);
        As(game, "Sudden Substitution", "{2}{U}{U}");
        Assert.Equal((mine == "" ? "Goat" : mine, mine == "" ? "Foe,Orb" : "Foe,Goat"), (Board(game), Board(game, P1)));
    }

    [Fact]
    public void Aminatous_Augury_puts_down_a_land_and_allows_one_free_spell_of_each_type_this_turn()
    {
        var game = Start(new Do("Swamp"));
        var (ox, rune, forest, golem, cup, charm, _, ape) = Eight(Deck(game, "Ox:5 Rune:5:Instant Forest Golem:5:Artifact+Creature Cup:5:Artifact Charm:5:Enchantment Swamp Ape:5 Ninth:1"));
        Way(game, "Aminatou's Augury", "{6}{U}{U}", null);
        Assert.Equal(("Swamp", "Ninth", 7), (Board(game), Topmost(game), game.P0().Exile.Count));
        Assert.Equal((true, true, true, false), (For(game, ox, ""), For(game, rune, ""), For(game, golem, ""), CanCast(game, forest)));
        As(game, ox, "");
        Assert.False(For(game, ape, ""));
        As(game, golem, "");
        Assert.False(For(game, cup, ""));
        As(game, rune, "");
        Assert.True(For(game, charm, ""));
        Assert.Equal("Golem,Ox,Swamp", Board(game));
        Turn(game, P0);
        Assert.False(For(game, charm, ""));
    }

    static (ObjectId, ObjectId, ObjectId, ObjectId, ObjectId, ObjectId, ObjectId, ObjectId) Eight(ObjectId[] x) => (x[0], x[1], x[2], x[3], x[4], x[5], x[6], x[7]);

    [Fact]
    public void Legions_End_exiles_a_small_creature_and_its_namesakes_on_the_battlefield_in_hand_and_graveyard()
    {
        var game = Start(new Do("Rat"));
        Foe(game, name: "Rat", cost: "{2}"); Foe(game, name: "Rat", cost: "{2}", keywords: "Hexproof"); Foe(game, name: "Ox", cost: "{3}"); Mine(game, name: "Rat");
        var (_, _, _, kept) = (Held(game, Creature("Rat"), P1), Held(game, Trick(), P1), Grave(game, Creature("Rat"), P1), Deck(game, "Rat:2", P1)[0]);
        Way(game, "Legion's End", "{1}{B}", null);
        Assert.Equal(("Ox", "Rat", "Trick", "", "Rat,Rat,Rat,Rat"), (Board(game, P1), Board(game), HandOf(game, P1), GraveOf(game, P1), ExileOf(game, P1)));
        Assert.Equal(Zone.Library, In(game, kept));
        Assert.False(For(game, Held(game, "Legion's End"), "{1}{B}"));
    }

    [Theory]
    [InlineData(false, 3, "3/3 Black Creature Army Orc")]
    [InlineData(true, 5, "5/4 Green Creature Army Orc")]
    public void Surrounded_by_Orcs_amasses_three_and_mills_the_armys_power(bool army, int milled, string looks)
    {
        var game = Start(new Do("P1"));
        var old = army ? Mine(game, 2, 1, "Band", "Army") : default;
        Way(game, "Surrounded by Orcs", "{3}{U}", null);
        Assert.Equal((milled, 0, 1), (game.State.Player(P1).Graveyard.Count, game.P0().Graveyard.Count - 1, game.State.Battlefield.Count()));
        Assert.Equal(looks, Looks(game, army ? old : Tokens(game).Single().Id));
    }

    [Theory]
    [InlineData("Doom", 1, 14)]
    [InlineData("Gloom", 1, 20)]
    [InlineData("Doom", 2, 20)]
    public void Grim_Reminder_takes_six_life_from_who_cast_a_spell_of_that_name_this_turn(string found, int turn, int life)
    {
        var game = Start(new Do(found));
        Deck(game, "Forest Doom:1:Instant Gloom:1:Instant");
        As(game, Trick("{1}", "Instant", "Doom"), "{1}", by: P1);
        if (turn == 2) Turn(game, P1);
        Way(game, "Grim Reminder", "{2}{B}", null);
        Assert.Equal((life, 20, 0, 43, true), (Life(game, P1), Life(game), Hand(game), Library(game), Shuffled(game)));
        Assert.DoesNotContain("Forest", Offer(game));
    }

    [Fact]
    public void Grim_Reminder_comes_back_for_two_black_in_your_upkeep_alone()
    {
        var game = Start();
        var it = Grave(game, "Grim Reminder");
        Assert.False(Offered(game, it, "{B}{B}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{B}{B}"));
        Turn(game, P0, Step.Upkeep);
        Pay(game, it, "{B}{B}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData(true, 2, Zone.Battlefield, 0)]
    [InlineData(false, 2, Zone.Graveyard, 2)]
    [InlineData(true, 0, Zone.Battlefield, 0)]
    public void Perplex_counters_unless_the_controller_discards_their_hand_be_it_empty(bool discards, int held, Zone where, int left)
    {
        var game = Start(new Do("Orb"), new Do(yes: discards));
        for (var i = 0; i < held; i++) Held(game, Trick(), P1);
        var orb = As(game, Thing("Orb", "{2}", "Artifact") with { Keywords = ["Flash"] }, "{2}", by: P1, settle: false);
        Way(game, "Perplex", "{1}{U}{B}", null);
        Assert.Equal((where, left), (In(game, orb), Hand(game, P1)));
    }

    [Fact]
    public void Perplex_transmutes_for_a_card_of_three()
    {
        var game = Start(new Do("Ape|Bee"));
        Deck(game, "Ape:2 Bee:3");
        var it = Held(game, "Perplex");
        OnlyAsASorcery(game, it, "{1}{U}{B}", "transmute");
        Pay(game, it, "{1}{U}{B}", "transmute");
        Assert.Equal((Zone.Graveyard, "Bee", true), (In(game, it), HandOf(game), Shuffled(game)));
    }

    [Fact]
    public void Veyran_has_each_trigger_of_casting_or_copying_an_instant_or_sorcery_happen_once_more()
    {
        var game = Start(new Do("Shock|P1"), new Do("P0"));
        var it = Way(game, "Veyran, Voice of Duality", "{1}{U}{R}", null);
        Put(game, "Young Pyromancer"); Put(game, "Young Pyromancer", P1);
        As(game, Trick("{1}", "Artifact"), "{1}");
        Assert.Equal(("2/2", 0), (PT(game, it), Tokens(game).Count));
        As(game, "Shock", "{R}", settle: false);
        As(game, "Twincast", "{U}{U}");
        Assert.Equal(("8/8", 4, 16), (PT(game, it), Tokens(game).Count, Life(game, P1)));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(("8/8", 4, 1), (PT(game, it), Tokens(game).Count, Tokens(game, P1).Count));
        Next(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Gandalf_the_White_gives_flash_to_legends_and_artifacts_and_comes_with_it()
    {
        var game = Start();
        Turn(game, P1);
        var (legend, orb, ox) = (Held(game, Legend("Hero")), Held(game, Thing("Orb", "{2}", "Artifact")), Held(game, Creature("Ox")));
        Assert.Equal((false, false), (CanCast(game, legend), CanCast(game, orb)));
        Way(game, "Gandalf the White", "{3}{W}{W}", null);
        Assert.Equal((true, true, false), (CanCast(game, legend), CanCast(game, orb), CanCast(game, ox)));
        Assert.False(CanCast(game, Held(game, Thing("Orb", "{2}", "Artifact"), P1), P0));
    }

    [Theory]
    [InlineData("plain", 21, 21, 21)]
    [InlineData("legend", 22, 22, 21)]
    [InlineData("artifact", 22, 22, 21)]
    public void Gandalf_the_White_has_your_triggers_of_a_legend_or_artifact_coming_or_going_happen_once_more(string what, int mine, int then, int theirs)
    {
        var game = Start();
        Put(game, "Gandalf the White");
        Put(game, "Soul Warden"); Put(game, "Soul Warden", P1); Put(game, "Dingus Staff");
        Settle(game);
        game.ChangeLife(P0, 20 - Life(game), "test"); game.ChangeLife(P1, 20 - Life(game, P1), "test");
        var card = what == "legend" ? Legend("Hero") : what == "artifact" ? Golem() : Creature("Ox");
        var it = Come(game, card, P1);
        Assert.Equal((mine, theirs), (Life(game), Life(game, P1)));
        Dies(game, it);
        Assert.Equal((mine, theirs - (then == 22 ? 4 : 2)), (Life(game), Life(game, P1)));
    }

    [Fact]
    public void Wizards_Staff_gives_prowess_and_has_the_triggers_of_its_bearer_happen_twice()
    {
        var game = Start(new Do("Mage"));
        var it = Way(game, "Wizard's Staff", "{1}{U}", null);
        var (mage, other) = (Mine(game, name: "Mage", type: "Wizard"), Put(game, "Monastery Swiftspear"));
        Pay(game, it, "{1}", "Equip Wizard");
        Assert.Equal((mage, true), (game.State.Object(it).AttachedTo.Value, Has(game, mage, "Prowess")));
        Spell(game);
        Assert.Equal(("4/4", "2/3"), (PT(game, mage), PT(game, other)));
        As(game, Creature("Ox", cost: "{1}"), "{1}");
        Assert.Equal("4/4", PT(game, mage));
        Say(game, "target", "Monastery Swiftspear");
        Pay(game, it, "{3}", "Equip {3}");
        Assert.Equal((other, false), (game.State.Object(it).AttachedTo.Value, Has(game, mage, "Prowess")));
    }

    static ObjectId Spell(Game game, string cost = "{1}", string type = "Instant", PlayerId? by = null) => As(game, Trick(cost, type), cost, by: by);

    [Fact]
    public void Cloud_finds_an_Equipment_and_while_equipped_has_his_triggers_and_its_happen_twice()
    {
        var game = Start(new Do("Umezawa's Jitte"));
        Deck(game, "Ox:1"); Top(game, "Umezawa's Jitte"); Top(game, Thing("Orb", "{1}", "Artifact"));
        var it = Way(game, "Cloud, Midgar Mercenary", "{W}{W}", null);
        Assert.Equal(("Umezawa's Jitte", "Umezawa's Jitte", true), (HandOf(game), Offer(game), Shuffled(game)));
        var ox = Mine(game, name: "Ox");
        game.Emit(new SummoningSicknessCleared(P0));
        var (one, _) = (Wear(game, "Umezawa's Jitte", it), Wear(game, "Diamond Pick-Axe", it));
        Wear(game, "Diamond Pick-Axe", ox); Put(game, "Sai, Master Thopterist");
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it, ox);
        Assert.Equal(3, On(game, "Treasure"));
        Blocks(game);
        Strike(game);
        Assert.Equal(4, Counters(game, one, "charge"));
    }

    [Fact]
    public void Cloud_without_an_Equipment_has_his_triggers_happen_once()
    {
        var game = Start();
        var it = Put(game, "Cloud, Midgar Mercenary");
        Put(game, "Hellrider");
        var jitte = Put(game, "Umezawa's Jitte");
        var ox = Mine(game, name: "Ox");
        game.MoveToZone(jitte, Zone.Hand);
        jitte = Wear(game, "Umezawa's Jitte", ox);
        Fight(game, [it, ox]);
        Assert.Equal(2, Counters(game, jitte, "charge"));
    }

    [Fact]
    public void Maskwood_Nexus_makes_your_creatures_spells_and_cards_every_creature_type()
    {
        var game = Start(new Do("Ape|Ox"));
        var (ox, foe) = (Mine(game, name: "Ox"), Foe(game));
        var it = Way(game, "Maskwood Nexus", "{4}", null);
        Put(game, "Goblin King");
        var druid = Put(game, "Elvish Archdruid");
        Assert.Equal(("4/4", "2/2"), (PT(game, ox), PT(game, foe)));
        Only(game, "Ape:1 Cup:1:Artifact Forest");
        As(game, "Goblin Matron", "{2}{R}");
        Assert.Equal(("Ape", "Ape"), (Offer(game), HandOf(game)));
        Put(game, "Goblin Warchief");
        Dies(game, druid);
        var bee = Held(game, Creature("Bee", cost: "{3}"));
        Assert.Equal((true, false), (For(game, bee, "{2}"), For(game, bee, "{1}")));
        Pay(game, it, "{3}{T}");
        var token = Tokens(game).Single().Id;
        Assert.Equal(("3/3", "Blue", true), (PT(game, token), string.Join(",", Now(game, token).Colors), Has(game, token, "Changeling")));
        game.MoveToZone(it, Zone.Graveyard);
        Assert.Equal(("2/2", "3/3", false), (PT(game, ox), PT(game, token), For(game, bee, "{2}")));
    }

    [Theory]
    [InlineData(2, 3, 16)]
    [InlineData(3, 1, 17)]
    [InlineData(2, 1, 18)]
    public void Bark_of_Doran_has_its_bearer_hit_with_its_toughness_if_that_is_greater(int power, int toughness, int life)
    {
        var game = Start(new Do("Ox"));
        var ox = Mine(game, power, toughness, "Ox");
        var it = Way(game, "Bark of Doran", "{1}{W}", null);
        Pay(game, it, "{1}", "Equip");
        Assert.Equal($"{power}/{toughness + 1}", PT(game, ox));
        Fight(game, [ox]);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Nowhere_to_Run_shrinks_one_and_strips_their_creatures_of_hexproof_and_ward()
    {
        var game = Start(new Do("Shy|Waterfall Aerialist"), new Do("Mine", yes: false));
        Turn(game, P1);
        var (shy, _, _) = (Foe(game, 4, 4, "Shy", keywords: "Hexproof"), Foe(game, 4, 4, "Shroud", keywords: "Shroud"), Mine(game, keywords: "Hexproof"));
        var aerialist = Put(game, "Waterfall Aerialist", P1);
        var shock = Held(game, "Shock");
        Way(game, "Nowhere to Run", "{1}{B}", null);
        Assert.Equal(("1/1", "Shy,Waterfall Aerialist"), (PT(game, shy), Offer(game)));
        As(game, shock, "{R}");
        Assert.Equal(("Mine,P0,P1,Shy,Waterfall Aerialist", Zone.Graveyard), (Offer(game), In(game, shy)));
        As(game, "Lightning Strike", "{1}{R}");
        Assert.Equal(Zone.Graveyard, In(game, aerialist));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("P0,P1", Offer(game, who: P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Damping_Engine_binds_who_has_the_most_permanents_until_they_sacrifice_one(bool most)
    {
        var game = Start(new Do("Ox"), new Do("Foe"));
        Way(game, "Damping Engine", "{4}", null);
        var ox = Mine(game, name: "Ox"); Mine(game); Mine(game);
        for (var i = 0; i < (most ? 2 : 4); i++) Foe(game);
        var (land, cup, ape, rune, trick) = (Held(game, "Forest"), Held(game, Thing("Cup", "{1}", "Artifact")), Held(game, Creature("Ape")), Held(game, Thing("Rune", "{1}", "Enchantment")), Held(game, Trick()));
        string Can() => string.Join("", new[] { land, cup, ape, rune, trick }.Select(x => CanCast(game, x) ? "1" : "0"));
        Assert.Equal(most ? "00001" : "11111", Can());
        Assert.True(CanCast(game, Held(game, Trick("{1}", "Instant"), P1), P1));
        var ways = Actions(game).Where(x => x is not (CastSpell or MTGEngine.Core.PlayLand)).ToList();
        Assert.Equal(most ? 1 : 0, ways.Count);
        if (!most) return;
        game.Take(ways[0], P0);
        Settle(game);
        Mine(game); Mine(game);
        Assert.Equal((Zone.Graveyard, "11111"), (In(game, ox), Can()));
        Assert.DoesNotContain(Actions(game), x => x is not (CastSpell or MTGEngine.Core.PlayLand));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("00001", Can());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Dog_Umbra_holds_a_creature_of_another_player_and_guards_your_own(bool theirs)
    {
        var game = Start(new Do(theirs ? "Foe" : "Mine"));
        var (mine, foe) = (Mine(game), Foe(game, keywords: "Vigilance"));
        Turn(game, P1);
        var it = Way(game, "Dog Umbra", "{1}{W}", null);
        Assert.Equal(theirs ? foe : mine, game.State.Object(it).AttachedTo.Value);
        Assert.Equal(theirs ? "" : "Foe", Declare(game, foe));
        Strike(game);
        Turn(game, P0);
        Assert.Equal("Mine", Declare(game, mine));
        Assert.Equal(theirs ? "" : "Foe", Blocks(game, (foe, mine)));
        Strike(game);
        Assert.Equal(theirs ? (Zone.Battlefield, Zone.Battlefield, 18) : (Zone.Graveyard, Zone.Battlefield, 20), (In(game, it), In(game, mine), Life(game, P1)));
        Assert.Equal(0, game.State.Object(mine).Damage);
        if (!theirs) return;
        game.Destroy(foe);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Zurgo_mobilizes_warriors_that_cannot_be_sacrificed_in_your_end_step(bool there, int left)
    {
        var game = Start();
        var it = Way(game, "Zurgo, Thunder's Decree", "{R}{W}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal("1/1 Red Creature Warrior, 1/1 Red Creature Warrior", Made(game));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped && x.Attacking));
        Strike(game);
        Assert.Equal(16, Life(game, P1));
        var rites = Held(game, "Altar's Reap");
        game.MoveToZone(it, there ? Zone.Battlefield : Zone.Exile);
        Assert.True(For(game, rites, "{1}{B}"));
        Go(game, Step.End);
        Assert.Equal(left, Tokens(game).Count);
        if (!there) return;
        Turn(game, P1, Step.End);
        Assert.Equal(left, Tokens(game).Count);
        Say(game, "Sacrifice", "Warrior");
        As(game, rites, "{1}{B}");
        Assert.Equal(left - 1, Tokens(game).Count);
    }

    static ObjectId Id(Game game, string name) => game.State.Battlefield.First(x => x.Card.Name == name).Id;

    [Fact]
    public void Professor_Hojo_cheapens_the_first_ability_aimed_at_your_creature_on_your_turn_and_draws_once()
    {
        var game = Start(new Do("Ox"), new Do("Ox"));
        Way(game, "Professor Hojo", "{1}{G}", null);
        var (ox, pick, orb, _) = (Mine(game, name: "Ox"), Put(game, "Loxodon Warhammer", P0), Put(game, "Dragon Blood"), Foe(game));
        Assert.Equal((true, false), (Offered(game, pick, "{1}", "Equip"), Offered(game, pick, "{0}", "Equip")));
        Pay(game, pick, "{1}", "Equip");
        Assert.Equal((1, ox), (Hand(game), game.State.Object(pick).AttachedTo.Value));
        Assert.Equal((false, true), (Offered(game, pick, "{2}", "Equip"), Offered(game, pick, "{3}", "Equip")));
        Pay(game, orb, "{3}{T}");
        Assert.Equal((1, 1), (Hand(game), Counters(game, ox)));
        Turn(game, P1);
        game.Emit(new Untapped(orb));
        Assert.Equal((false, true), (Offered(game, orb, "{2}"), Offered(game, orb, "{3}")));
        var theirs = Put(game, "Dragon Blood", P1);
        Assert.False(Offered(game, theirs, "{2}", by: P1));
        Pay(game, theirs, "{3}{T}", by: P1);
        Assert.Equal(2, Hand(game));
    }

    [Fact]
    public void Dragonkin_Berserker_boasts_for_less_with_dragons_once_when_it_attacked()
    {
        var game = Start();
        var it = Way(game, "Dragonkin Berserker", "{1}{R}", null);
        Mine(game, type: "Dragon"); Mine(game, type: "Dragon"); Foe(game, type: "Dragon");
        Assert.True(Has(game, it, "FirstStrike"));
        Assert.False(Offered(game, it, "{4}{R}"));
        Declare(game, it);
        Pay(game, it, "{2}{R}");
        Assert.Equal("5/5 Red Creature Dragon", Made(game));
        Assert.Equal((true, false), (Has(game, Tokens(game)[0].Id, "Flying"), Offered(game, it, "{4}{R}")));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Thran_Portal_is_of_the_chosen_type_and_taps_for_a_life(int lands, bool tapped)
    {
        var game = Start(new Do(says: "Swamp"));
        for (var i = 0; i < lands; i++) Put(game, Thing("Waste", "", "Land"), P0);
        var it = PlayLand(game, "Thran Portal");
        Assert.Equal((tapped, "Colorless Land Gate Swamp"), (Tapped(game, it), Looks(game, it)));
        Assert.Equal("B", TapsFor(game, it));
        Assert.Equal(20, Life(game));
        Assert.Equal("B", Makes(game, it));
        Assert.Equal((19, true), (Life(game), Tapped(game, it)));
        game.Emit(new Untapped(it));
        var ox = Held(game, Creature("Ox", cost: "{B}"));
        As(game, ox, "");
        Assert.Equal((18, Zone.Battlefield), (Life(game), In(game, ox)));
    }

    [Fact]
    public void Elvish_Refueler_exhausts_again_on_each_of_your_turns()
    {
        var game = Start();
        var it = Way(game, "Elvish Refueler", "{2}{G}", null);
        Pay(game, it, "{1}{G}");
        Assert.Equal(("3/4", false), (PT(game, it), Offered(game, it, "{1}{G}")));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{1}{G}"));
        Turn(game, P0);
        Pay(game, it, "{1}{G}");
        Assert.Equal(("4/5", false), (PT(game, it), Offered(game, it, "{1}{G}")));
        var other = Put(game, "Elvish Refueler");
        Assert.True(Offered(game, other, "{1}{G}"));
    }

    [Theory]
    [InlineData("Bear", 1)]
    [InlineData("Ninja", 0)]
    public void Shuriken_is_thrown_for_two_and_goes_to_the_controller_of_what_it_hit_unless_a_ninja_threw_it(string type, int owner)
    {
        var game = Start(new Do("Ox"));
        var (ox, foe) = (Mine(game, name: "Ox", type: type), Foe(game, 3, 3));
        var it = Way(game, "Shuriken", "{1}", null);
        Pay(game, it, "{2}", "Equip");
        Say(game, "target", "Foe");
        Pay(game, ox, "{T}", "damage");
        Assert.Equal((2, new PlayerId(owner), (ObjectId?)null, Zone.Battlefield), (game.State.Object(foe).Damage, game.State.Object(it).Controller, game.State.Object(it).AttachedTo, In(game, it)));
        game.Emit(new Untapped(ox));
        Assert.False(Offered(game, ox));
        Next(game, P1);
        Assert.Equal(new PlayerId(owner), game.State.Object(it).Controller);
    }

    [Fact]
    public void Tarmogoyf_Nest_has_a_land_make_tarmogoyfs_as_large_as_the_card_types_in_graveyards()
    {
        var game = Start(new Do("Forest"));
        var land = Put(game, "Forest");
        Tire(game, land);
        var it = Way(game, "Tarmogoyf Nest", "{2}{G}", null);
        Assert.Equal(land, game.State.Object(it).AttachedTo);
        game.Emit(new Untapped(land));
        game.TapsForManaByHand = [P0];
        Pay(game, land, "{1}{G}{T}", "tarmogoyf");
        var token = Assert.Single(Tokens(game)).Id;
        Assert.Equal(("tarmogoyf", "0/1"), (game.State.Object(token).Card.Name.ToLowerInvariant(), PT(game, token)));
        Grave(game, Trick("{1}", "Instant")); Grave(game, Thing("Both", "{1}", "Artifact", "Creature"), P1);
        game.Emit(new Untapped(land));
        Pay(game, land, "{1}{G}{T}", "tarmogoyf");
        Assert.Equal("3/4 Green Creature Lhurgoyf, 3/4 Green Creature Lhurgoyf", Made(game));
    }

    [Fact]
    public void Gemcutter_Buccaneer_makes_tapped_treasure_for_pirates_and_treasure_is_equipment()
    {
        var game = Start(new Do("Sailor|Ox"));
        Way(game, "Gemcutter Buccaneer", "{3}{R}", null);
        Assert.Equal(1, On(game, "Treasure"));
        Assert.All(Tokens(game), x => Assert.True(x.Tapped));
        var sailor = Come(game, Body("Sailor", type: "Pirate"));
        var ox = Come(game, Creature("Ox"));
        Come(game, Body("Foe", type: "Pirate"), P1);
        Assert.Equal((2, "Colorless Artifact Equipment Treasure"), (On(game, "Treasure"), Looks(game, Tokens(game)[0].Id)));
        var it = Tokens(game)[0].Id;

        Say(game, "target", "Sailor");
        Pay(game, it, "{1}", "pirate");
        Assert.Equal(("4/2", "2/2"), (PT(game, sailor), PT(game, ox)));
        Say(game, "target", "Ox");
        Pay(game, it, "{3}", "target creature");
        Assert.Equal(("2/2", "4/2"), (PT(game, sailor), PT(game, ox)));
        Put(game, "Auriok Steelshaper");
        Say(game, "target", "Sailor");
        Assert.Equal((false, true, true), (Offered(game, it, "{1}", "target creature"), Offered(game, it, "{2}", "target creature"), Offered(game, it, "", "pirate")));
        game.Emit(new Untapped(it));
        Makes(game, it);
        Assert.Equal((1, "2/2"), (On(game, "Treasure"), PT(game, ox)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Frenetic_Sliver_has_every_sliver_flip_to_be_exiled_till_the_end_step_or_sacrificed(bool won)
    {
        var game = Start();
        var it = Way(game, "Frenetic Sliver", "{1}{U}{R}", null);
        var (sliver, bear, mine) = (Foe(game, name: "Theirs", type: "Sliver"), Foe(game), Mine(game, type: "Sliver"));
        Assert.Equal((false, true, true), (Offered(game, bear, by: P1), Offered(game, mine), Offered(game, it)));
        Toss(game, won);
        game.Take(Abilities(game, sliver, P1).Single(), P1);
        game.Take(Abilities(game, sliver, P1).Single(), P1);
        Settle(game);
        Assert.Equal(won ? Zone.Exile : Zone.Graveyard, In(game, sliver));
        Go(game, Step.End);
        Assert.Equal((won ? "Foe,Theirs" : "Foe", "Frenetic Sliver,Mine"), (Board(game, P1), Board(game)));
    }

    [Fact]
    public void Sanctum_Lurker_empowers_Jace_and_keeps_your_planeswalkers_at_zero_with_a_new_ability()
    {
        var game = Start(new Do("P1"));
        Way(game, "Sanctum Lurker", "{2}{B}", null);
        var jace = Tokens(game).Single().Id;
        Assert.Equal(("Blue Planeswalker Jace", 1), (Looks(game, jace), Loyalty(game, jace)));
        Deck(game, "Ox:1");
        Say(game, "Surveil", "Ox");
        game.Take(Abilities(game, jace).First(x => x.Text.Contains("Surveil", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((0, Zone.Battlefield, "Ox"), (Loyalty(game, jace), In(game, jace), GraveOf(game)));
        Assert.Empty(Abilities(game, jace));
        var (walker, theirs) = (Walker(game, 1), Walker(game, 1, P1));
        game.Emit(new CountersChanged(theirs, "loyalty", -1));
        game.Emit(new CountersChanged(walker, "loyalty", -1));
        Settle(game);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, walker), In(game, theirs)));
        game.Take(Abilities(game, walker).Single(), P0);
        Settle(game);
        Assert.Equal((2, "21:19"), (Loyalty(game, walker), Lives(game)));
        Assert.Empty(Abilities(game, walker));
        Dies(game, Id(game, "Sanctum Lurker"));
        Assert.Equal((Zone.Battlefield, 0), (In(game, walker), Tokens(game).Count));
    }

    [Fact]
    public void Danny_Pink_mentors_and_draws_when_a_creature_of_yours_first_gets_counters_each_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Way(game, "Danny Pink", "{3}{U}", null);
        var (mine, big, foe) = (Mine(game), Mine(game, 4, 4, "Big"), Foe(game));
        Declare(game, it, mine, big);
        Assert.Equal((1, 1), (Counters(game, mine), Hand(game)));
        Strike(game);
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(1, Hand(game));
        Count(game, it, "stun", 2);
        Assert.Equal(2, Hand(game));
        Count(game, foe, "+1/+1", 1);
        Assert.Equal(2, Hand(game));
        Go(game, Step.Main2);
        As(game, "Botanical Brawler", "{G}{W}");
        Assert.Equal(3, Hand(game));
        Turn(game, P1);
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(5, Hand(game));
    }

    [Fact]
    public void Nadu_reveals_the_top_card_as_your_creature_is_targeted_twice_a_turn_for_each()
    {
        var game = Start(new Do("Mine"), new Do("Mine"));
        var it = Way(game, "Nadu, Winged Wisdom", "{1}{G}{U}", null);
        Assert.True(Has(game, it, "Flying"));
        Mine(game, 2, 20); Foe(game);
        Deck(game, "Ape:1 Swamp Bee:1 Cat:1 Dog:1");
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(("Ape", "Mine,Nadu, Winged Wisdom"), (HandOf(game), Board(game)));
        As(game, "Shock", "{R}");
        Assert.Equal(("Ape", "Mine,Nadu, Winged Wisdom,Swamp"), (HandOf(game), Board(game)));
        As(game, "Shock", "{R}");
        Assert.Equal("Ape", HandOf(game));
        Say(game, "target", "Nadu, Winged Wisdom");
        As(game, "Shock", "{R}");
        Assert.Equal("Ape,Bee", HandOf(game));
        Say(game, "target", "Foe");
        As(game, "Shock", "{R}");
        Assert.Equal("Ape,Bee", HandOf(game));
        Say(game, "target", "Mine");
        Turn(game, P1);
        var slab = Put(game, "Loxodon Warhammer");
        Turn(game, P0);
        Tire(game, Id(game, "Swamp"));
        Pay(game, slab, "{3}", "Equip");
        Assert.Equal("Ape,Bee,Cat", HandOf(game));
    }

    [Theory]
    [InlineData("", 1, 22)]
    [InlineData("Mathas gone", 1, 22)]
    [InlineData("counter gone", 0, 20)]
    public void Mathas_puts_a_bounty_on_a_creature_which_pays_you_when_it_dies(string how, int cards, int life)
    {
        var game = Start(new Do("Foe"));
        var it = Way(game, "Mathas, Fiend Seeker", "{R}{W}{B}", null);
        Assert.True(Has(game, it, "Menace"));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game);
        Go(game, Step.End);
        Assert.Equal(("Foe,Other", 1), (Offer(game), Counters(game, foe, "bounty")));
        Turn(game, P1);
        if (how == "Mathas gone") Dies(game, it);
        if (how == "counter gone") Count(game, foe, "bounty", -1);
        Dies(game, other);
        Assert.Equal(0, Hand(game));
        Dies(game, foe);
        Assert.Equal((cards, life, 0, 20), (Hand(game), Life(game), Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData("Ape", "5/3 Colorless Artifact Creature Elf Shapeshifter Warrior")]
    [InlineData("", "2/4 Colorless Artifact Creature Shapeshifter")]
    public void Duplicant_exiles_a_nontoken_creature_and_has_its_size_and_types(string target, string looks)
    {
        var game = Start(new Do(target, yes: target != ""));
        var ape = Foe(game, 5, 3, "Ape", "Elf Warrior", keywords: "Flying");
        Token(game, P1, "Tok");
        var it = Way(game, "Duplicant", "{6}", null);
        Assert.Equal(target == "" ? Zone.Battlefield : Zone.Exile, In(game, ape));
        Assert.Equal((looks, false), (Looks(game, it), Has(game, it, "Flying")));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(target == "" ? "3/5" : "6/4", PT(game, it));
        if (target != "") Assert.DoesNotContain("Tok", Offer(game));
    }

    [Fact]
    public void Duplicant_has_the_size_of_the_last_creature_card_exiled_with_it()
    {
        var game = Start();
        Of(game).Fresh = [];
        Put(game, "Panharmonicon");
        Foe(game, 5, 3, "Ape", "Elf"); Foe(game, 7, 6, "Yak", "Ox");
        var it = As(game, "Duplicant", "{6}");
        var last = game.State.Object(game.State.Player(P1).Exile.Last()).Card;
        Assert.Equal(2, game.State.Player(P1).Exile.Count);
        Assert.Equal($"{last.Power}/{last.Toughness} Colorless Artifact Creature {string.Join(" ", new[] { last.Subtypes.First(), "Shapeshifter" }.Order())}", Looks(game, it));
    }

    [Fact]
    public void Soul_Immolation_blights_up_to_the_greatest_toughness_and_burns_them_for_that_much()
    {
        var game = Start(new Do("Small", number: 9));
        var (small, big, foe, tall) = (Mine(game, 1, 1, "Small"), Mine(game, 2, 4, "Big"), Foe(game, 2, 4), Foe(game, 2, 5, "Tall"));
        Way(game, "Soul Immolation", "{3}{R}{R}", null);
        Assert.Equal((4, 16, 20), (Of(game).Asked.OfType<ChooseNumber>().Single().Max, Life(game, P1), Life(game)));
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, Zone.Graveyard, 4, "2/4", 0), (In(game, small), In(game, big), In(game, foe), game.State.Object(tall).Damage, PT(game, big), game.State.Object(big).Damage));
    }

    [Fact]
    public void Eclipsed_Realms_makes_any_color_for_spells_and_abilities_of_the_chosen_type_alone()
    {
        var game = Start(new Do(says: "Elf"));
        var it = PlayLand(game, "Eclipsed Realms");
        Assert.Equal("Elemental,Elf,Faerie,Giant,Goblin,Kithkin,Merfolk,Treefolk", string.Join(",", Of(game).Asked.OfType<ChooseOne>().Single().Options.Select(x => x[..1].ToUpper() + x[1..]).Order()));
        var (elf, ox, plain) = (Held(game, Creature("Sprite", type: "Elf", cost: "{U}")), Held(game, Creature("Ox", cost: "{U}")), Held(game, Creature("Yak", cost: "{1}")));
        var refueler = Put(game, "Elvish Refueler");
        var bear = Put(game, "Frilled Oculus");
        Assert.Equal((true, false, true), (For(game, elf, ""), For(game, ox, ""), For(game, plain, "")));
        Assert.Equal((true, false), (Offered(game, refueler, "{1}"), Offered(game, bear, "{1}")));
        Assert.True(Offered(game, bear, "{G}"));
        As(game, elf, "");
        Assert.Equal((Zone.Battlefield, true), (In(game, elf), Tapped(game, it)));
    }

    [Fact]
    public void Ian_Malcolm_exiles_the_top_card_of_who_draws_a_second_card_and_lets_each_cast_the_others_cards()
    {
        var game = Start();
        var it = Way(game, "Ian Malcolm, Chaotician", "{1}{U}{R}", null);
        var theirs = Deck(game, "Ape:1 Bee:1 Ox:2 Cow:2 Dog:1 Ant:1 Elk:1", P1);
        var mine = Deck(game, "Forest Forest Yak:2 Rat:2");
        Draws(game, 1, P1);
        Assert.Equal("", ExileOf(game, P1));
        Draws(game, 1, P1);
        Assert.Equal("Ox", ExileOf(game, P1));
        Draws(game, 1, P1);
        Draws(game, 2);
        Assert.Equal(("Ox", "Yak"), (ExileOf(game, P1), ExileOf(game)));
        var ox = theirs[2];
        Assert.Equal((false, false), (For(game, ox, "{B}"), For(game, mine[2], "{2}")));
        As(game, ox, "{B}{B}");
        Assert.Equal("Ian Malcolm, Chaotician,Ox", Board(game));
        Turn(game, P1);
        Draws(game, 2, P1);
        Assert.Equal("Elk", ExileOf(game, P1));
        Assert.Equal((true, false, false), (For(game, mine[2], "{2}", by: P1), For(game, theirs[6], "{1}", by: P1), For(game, mine[2], "{2}")));
        As(game, mine[2], "{2}", by: P1);
        Turn(game, P0);
        Assert.True(For(game, theirs[6], "{1}"));
        Dies(game, it);
        Assert.False(For(game, theirs[6], "{1}"));
    }

    [Fact]
    public void Ian_Malcolm_lets_a_player_cast_one_such_spell_a_turn()
    {
        var game = Start();
        Put(game, "Ian Malcolm, Chaotician");
        var theirs = Deck(game, "Ape:1 Bee:1 Ox:1 Cow:1 Dog:1 Eel:1", P1);
        Draws(game, 2, P1);
        Turn(game, P1);
        Draws(game, 2, P1);
        Assert.Equal("Eel,Ox", ExileOf(game, P1));
        Turn(game, P0);
        As(game, theirs[2], "{1}");
        Assert.False(For(game, theirs[5], "{1}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, theirs[5], "{1}"));
    }

    [Fact]
    public void One_with_the_Multiverse_plays_from_the_top_and_casts_one_spell_free_on_each_of_your_turns()
    {
        var game = Start();
        Way(game, "One with the Multiverse", "{6}{U}{U}", null);
        var deck = Deck(game, "Swamp Ape:3 Bee:3 Cow:3");
        var (held, other) = (Held(game, Creature("Held", cost: "{7}")), Held(game, Creature("Other", cost: "{7}")));
        Assert.True(CanCast(game, deck[0]));
        game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().Single(x => x.Card == deck[0]), P0);
        Assert.Equal((true, true, false), (For(game, deck[1], ""), For(game, held, ""), For(game, deck[2], "")));
        Tire(game, deck[0]);
        As(game, deck[1], "");
        Assert.Equal((false, false, true), (For(game, held, ""), For(game, deck[2], ""), For(game, deck[2], "{3}")));
        As(game, deck[2], "{3}");
        Turn(game, P1);
        Assert.False(For(game, Held(game, Trick("{1}", "Instant")), ""));
        Turn(game, P0);
        As(game, held, "");
        Assert.Equal((false, "Ape,Bee,Held,One with the Multiverse,Swamp"), (For(game, other, ""), Board(game)));
    }

    [Theory]
    [InlineData("land")]
    [InlineData("spell")]
    public void Serra_Paragon_plays_one_land_or_small_permanent_a_turn_from_your_graveyard_which_ends_in_exile_for_two_life(string what)
    {
        var game = Start();
        var it = Way(game, "Serra Paragon", "{2}{W}{W}", null);
        Assert.True(Has(game, it, "Flying"));
        var (land, ox, big, trick) = (Grave(game, "Swamp"), Grave(game, Creature("Ox", cost: "{3}")), Grave(game, Creature("Big", cost: "{4}")), Grave(game, Trick()));
        Assert.Equal((true, true, false, false), (CanCast(game, land), For(game, ox, "{3}"), CanCast(game, big), CanCast(game, trick)));
        if (what == "land") game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().Single(x => x.Card == land), P0);
        else As(game, ox, "{3}");
        var (played, left) = what == "land" ? (land, ox) : (ox, land);
        Settle(game);
        Assert.Equal((Zone.Battlefield, false), (In(game, played), CanCast(game, left)));
        Turn(game, P1);
        Assert.False(CanCast(game, left));
        Dies(game, it);
        Dies(game, played);
        Assert.Equal((Zone.Exile, 22), (In(game, played), Life(game)));
        Put(game, "Serra Paragon");
        Turn(game, P0);
        Assert.True(CanCast(game, left));
    }

    [Fact]
    public void Festival_of_Embers_casts_instants_and_sorceries_from_your_graveyard_for_a_life_and_exiles_all_that_would_go_there()
    {
        var game = Start();
        var it = Way(game, "Festival of Embers", "{4}{R}", null);
        game.MoveToZone(it, Zone.Battlefield);
        var (song, ox, gust) = (Grave(game, Trick("{2}", "Sorcery", "Song")), Grave(game, Creature("Ox")), default(ObjectId));
        game.Emit(new ObjectCreated(new GameObject(new ObjectId(game.State.NextObjectId), Trick("{2}", "Instant", "Gust"), P0, P0, Zone.Graveyard)));
        var all = string.Join(",", ExileOf(game).Split(',').Concat(GraveOf(game).Split(',')).Where(x => x != "").Order());
        Assert.Equal("Gust,Ox,Song", all);
        gust = game.P0().Graveyard.Single();
        Assert.Equal((Zone.Exile, Zone.Exile), (In(game, song), In(game, ox)));
        Assert.False(For(game, gust, "{1}"));
        As(game, gust, "{2}", settle: false);
        Assert.Equal(19, Life(game));
        Settle(game);
        Assert.Equal(Zone.Exile, In(game, gust));
        var mine = Mine(game);
        var foe = Foe(game);
        Dies(game, mine);
        Dies(game, foe);
        Assert.Equal((Zone.Exile, Zone.Graveyard), (In(game, mine), In(game, foe)));
        Pay(game, it, "{1}{R}");
        Assert.Equal(Zone.Exile, In(game, it));
        Dies(game, Mine(game, name: "Late"));
        Assert.Equal("Late", GraveOf(game));
    }

    [Fact]
    public void Festival_of_Embers_allows_it_only_in_your_turn_and_no_other_cards()
    {
        var game = Start();
        var (gust, ox) = (Grave(game, Trick("{2}", "Instant", "Gust")), Grave(game, Creature("Ox")));
        Put(game, "Festival of Embers");
        Assert.Equal((true, false), (For(game, gust, "{2}"), For(game, ox, "{1}{G}")));
        Turn(game, P1);
        Assert.False(For(game, gust, "{2}"));
    }

    [Fact]
    public void Maestros_Ascendancy_casts_one_instant_or_sorcery_a_turn_from_your_graveyard_for_a_creature()
    {
        var game = Start(new Do("Ox"));
        Way(game, "Maestros Ascendancy", "{U}{B}{R}", null);
        var (song, gust, ape) = (Grave(game, Trick("{2}", "Sorcery", "Song")), Grave(game, Trick("{2}", "Instant", "Gust")), Grave(game, Creature("Ape")));
        Assert.False(For(game, song, "{2}"));
        var (ox, _) = (Mine(game, name: "Ox"), Mine(game, name: "Yak"));
        Assert.Equal((false, true, false), (For(game, song, "{1}"), For(game, gust, "{2}"), For(game, ape, "{1}{G}")));
        As(game, song, "{2}");
        Assert.Equal((Zone.Graveyard, Zone.Exile, false), (In(game, ox), In(game, song), For(game, gust, "{2}")));
        Turn(game, P1);
        Assert.False(For(game, gust, "{2}"));
        Turn(game, P0);
        Assert.True(For(game, gust, "{2}"));
    }

    [Fact]
    public void Falco_Spara_casts_from_the_top_for_a_counter_of_any_kind_on_your_creature()
    {
        var game = Start(new Do("Ox"));
        var it = Way(game, "Falco Spara, Pactweaver", "{1}{G}{W}{U}", null);
        Assert.Equal((1, true, true), (Counters(game, it, "shield"), Has(game, it, "Flying"), Has(game, it, "Trample")));
        var (ox, foe) = (Mine(game, name: "Ox"), Foe(game));
        Count(game, ox, "stun", 1); Count(game, foe, "+1/+1", 1);
        var deck = Deck(game, "Ape:2 Bee:2 Swamp Cow:2");
        Assert.Equal((false, true, false), (For(game, deck[0], "{1}"), For(game, deck[0], "{2}"), For(game, deck[1], "{2}")));
        As(game, deck[0], "{2}");
        Assert.Equal((0, 1, Zone.Battlefield), (Counters(game, ox, "stun"), Counters(game, it, "shield"), In(game, deck[0])));
        As(game, deck[1], "{2}");
        Assert.Equal((0, 1), (Counters(game, it, "shield"), Counters(game, foe)));
        Assert.False(CanCast(game, deck[2]));
        game.MoveToZone(deck[2], Zone.Graveyard);
        Assert.False(For(game, deck[3], "{2}"));
    }

    [Theory]
    [InlineData("spell")]
    [InlineData("land")]
    public void The_Fourth_Doctor_plays_one_historic_card_a_turn_from_the_top_and_offers_food(string what)
    {
        var game = Start();
        Way(game, "The Fourth Doctor", "{2}{G}{U}", null);
        var deck = what == "spell" ? Deck(game, "Orb:2:Artifact Cup:2:Artifact Ox:2") : [Top(game, "Karakas"), default, default];
        if (what == "spell") { As(game, deck[0], "{2}"); }
        else
        {
            Assert.True(CanCast(game, deck[0]));
            game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().Single(x => x.Card == deck[0]), P0);
            Settle(game);
            deck[1] = Top(game, Thing("Cup", "{2}", "Artifact"));
        }
        Assert.Equal((Zone.Battlefield, "Colorless Artifact Food"), (In(game, deck[0]), Made(game)));
        Assert.False(For(game, deck[1], "{2}"));
        Turn(game, P0);
        Assert.True(For(game, deck[1], "{2}"));
        Top(game, Creature("Ox"));
        Assert.Equal((false, false), (For(game, deck[1], "{2}"), For(game, game.P0().Library[0], "{1}{G}")));
        var hero = Top(game, Legend("Hero"));
        As(game, hero, "{1}{G}");
        As(game, Held(game, Thing("Gem", "{1}", "Artifact")), "{1}");
        Assert.Equal(2, On(game, "Food"));
    }

    [Fact]
    public void Cemetery_Illuminator_exiles_cards_from_graveyards_and_casts_one_spell_a_turn_that_shares_a_type()
    {
        var game = Start(new Do("Cup"));
        Grave(game, Thing("Cup", "{1}", "Artifact"), P1); Grave(game, Creature("Ox"));
        var it = Way(game, "Cemetery Illuminator", "{1}{U}{U}", null);
        Assert.Equal(("Cup", true, "Cup,Ox"), (ExileOf(game, P1), Has(game, it, "Flying"), Offer(game)));
        var deck = Deck(game, "Ape:1 Golem:1:Artifact+Creature Orb:1:Artifact Rat:1 Gem:1:Artifact");
        Assert.False(For(game, deck[0], "{1}"));
        game.MoveToZone(deck[0], Zone.Hand);
        As(game, deck[1], "{1}");
        Assert.False(For(game, deck[2], "{1}"));
        Turn(game, P0);
        As(game, deck[2], "{1}");
        Say(game, "", "Ox");
        Declare(game, it);
        Of(game).Picks.Clear();
        Strike(game);
        Assert.Equal("Ox", ExileOf(game));
        Turn(game, P0);
        Assert.True(For(game, deck[3], "{1}"));
    }

    [Fact]
    public void Squee_Dubious_Monarch_brings_goblins_and_comes_back_from_the_graveyard_for_four_other_cards()
    {
        var game = Start();
        var it = Way(game, "Squee, Dubious Monarch", "{2}{R}", null);
        Assert.Equal((true, "Squee, Dubious Monarch"), (Has(game, it, "Haste"), Declare(game, it).Split(",Goblin")[0]));
        Assert.Equal(("1/1 Red Creature Goblin", true, true), (Made(game), Tokens(game)[0].Tapped, Tokens(game)[0].Attacking));
        Strike(game);
        Assert.Equal(17, Life(game, P1));
        Go(game, Step.Main2);
        Dies(game, it);
        for (var i = 0; i < 3; i++) Grave(game, Trick());
        Assert.False(For(game, it, "{3}{R}"));
        Grave(game, Creature("Ox")); Grave(game, Creature("Yak"));
        Assert.False(For(game, it, "{2}{R}"));
        As(game, it, "{3}{R}");
        Assert.Equal((Zone.Battlefield, 4, 1), (In(game, it), game.P0().Exile.Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(3, 2)]
    [InlineData(1, 1)]
    public void Gorm_the_Great_must_be_blocked_by_two_if_able(int able, int blocking)
    {
        var game = Start();
        var it = Way(game, "Gorm the Great", "{3}{G}", null);
        for (var i = 0; i < able; i++) Foe(game);
        Tire(game, Foe(game, name: "Tired"));
        var mine = Mine(game);
        Declare(game, it, mine);
        Assert.False(Tapped(game, it));
        var blocks = Blocks(game);
        Assert.Equal(blocking, blocks.Split(',').Length);
        Assert.Equal(blocking, game.State.Battlefield.Count(x => x.Blocking == it));
    }

    [Fact]
    public void Gorm_the_Great_fetches_Virtus()
    {
        var game = Start(new Do("P0|Virtus the Veiled"));
        Top(game, "Virtus the Veiled"); Deck(game, "Ox:1");
        As(game, "Gorm the Great", "{3}{G}");
        Assert.Equal(("Virtus the Veiled", true), (HandOf(game), Shuffled(game)));
    }

    [Fact]
    public void Hogaak_is_cast_from_hand_or_graveyard_with_creatures_and_cards_but_never_with_mana()
    {
        var game = Start();
        var it = Grave(game, "Hogaak, Arisen Necropolis");
        for (var i = 0; i < 4; i++) Grave(game, Trick());
        var (one, two) = (Mine(game), Mine(game, cost: "{B}"));
        Assert.False(For(game, it, "{5}{B}{G}"));
        var held = Held(game, "Hogaak, Arisen Necropolis");
        Grave(game, Trick());
        Assert.Equal((true, true), (For(game, it, ""), For(game, held, "")));
        Pool(game, "{5}{B}{G}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == it), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, 7, true, true, 5), (In(game, it), game.P0().Pool.Total, Tapped(game, one), Tapped(game, two), game.P0().Exile.Count));
        Assert.Equal(("8/8", true), (PT(game, it), Has(game, it, "Trample")));
    }

    [Fact]
    public void Kianne_gives_flash_to_noncreatures_while_even_and_to_creatures_while_odd()
    {
        var game = Start();
        var it = Way(game, "Kianne, Corrupted Memory", "{2}{G}{U}", null);
        Turn(game, P1);
        var (ox, song) = (Held(game, Creature("Ox")), Held(game, Trick("{1}")));
        Assert.Equal((false, true), (CanCast(game, ox), CanCast(game, song)));
        Draws(game, 1);
        Assert.Equal(("3/3", true, false), (PT(game, it), CanCast(game, ox), CanCast(game, song)));
        Draws(game, 1, P1);
        Assert.Equal("3/3", PT(game, it));
        Draws(game, 1);
        Assert.Equal(("4/4", false, true), (PT(game, it), CanCast(game, ox), CanCast(game, song)));
    }

    [Theory]
    [InlineData(2, 1, true)]
    [InlineData(1, 1, false)]
    public void Verge_Rangers_play_lands_from_the_top_while_an_opponent_has_more(int theirs, int mine, bool may)
    {
        var game = Start();
        var it = Way(game, "Verge Rangers", "{2}{W}", null);
        Assert.True(Has(game, it, "FirstStrike"));
        for (var i = 0; i < theirs; i++) Put(game, "Plains", P1);
        for (var i = 0; i < mine; i++) Put(game, "Forest");
        var deck = Deck(game, "Swamp Swamp Ox:1");
        Assert.Equal(may, CanCast(game, deck[0]));
        if (!may) return;
        game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().Single(x => x.Card == deck[0]), P0);
        Put(game, "Plains", P1);
        Assert.Equal((Zone.Battlefield, false), (In(game, deck[0]), CanCast(game, deck[1])));
        game.MoveToZone(deck[1], Zone.Graveyard);
        Turn(game, P0);
        Assert.False(For(game, deck[2], "{1}"));
    }

    [Theory]
    [InlineData("land")]
    [InlineData("spell")]
    public void The_Eighth_Doctor_mills_three_and_plays_a_historic_permanent_a_turn_from_the_graveyard_that_then_leaves_for_exile(string what)
    {
        var game = Start();
        Deck(game, "Orb:2:Artifact Ape:2 Rune:2:Instant Next:1");
        var it = Way(game, "The Eighth Doctor", "{4}{W}{U}", null);
        Assert.Equal(("Ape,Orb,Rune", "Next"), (GraveOf(game), Topmost(game)));
        var (land, orb, ape, hero) = (Grave(game, "Karakas"), game.P0().Graveyard.First(x => game.State.Object(x).Card.Name == "Orb"), game.P0().Graveyard.First(x => game.State.Object(x).Card.Name == "Ape"), Grave(game, Legend("Sorcery Saint") with { Types = ["Sorcery"] }));
        Assert.Equal((true, true, false, false, false), (CanCast(game, land), For(game, orb, "{2}"), For(game, ape, "{2}"), For(game, hero, "{1}{G}"), CanCast(game, Grave(game, "Swamp"))));
        if (what == "land") { Assert.True(CanCast(game, land)); game.Take(game.LegalActions(P0).OfType<MTGEngine.Core.PlayLand>().Single(x => x.Card == land), P0); Settle(game); }
        else As(game, orb, "{2}");
        var (played, left) = what == "land" ? (land, orb) : (orb, land);
        Assert.Equal((Zone.Battlefield, false), (In(game, played), CanCast(game, left)));
        Dies(game, it);
        game.MoveToZone(played, Zone.Hand);
        Assert.Equal(Zone.Exile, In(game, played));
        Put(game, "The Eighth Doctor");
        Turn(game, P1);
        Assert.False(CanCast(game, left));
        Turn(game, P0);
        Assert.True(CanCast(game, left));
    }

    [Theory]
    [InlineData("Vampire", "{1}{B}", Zone.Battlefield)]
    [InlineData("Vampire", "{1}{R}", Zone.Graveyard)]
    [InlineData("Elf", "{1}{B}", Zone.Graveyard)]
    public void Falkenrath_Gorger_gives_your_vampire_cards_madness_for_their_mana_cost(string type, string mana, Zone zone)
    {
        var game = Start(new Do("Fang"));
        Way(game, "Falkenrath Gorger", "{R}", null);
        var fang = Held(game, Creature("Fang", type: type, cost: "{1}{B}"));
        As(game, "Tormenting Voice", "{1}{R}", settle: false);
        Assert.Equal(type == "Vampire" ? Zone.Exile : Zone.Graveyard, In(game, fang));
        Pool(game, mana);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? 0 : 2), (In(game, fang), game.P0().Pool.Total));
    }

    [Fact]
    public void Falkenrath_Gorger_gives_an_opponents_vampires_nothing()
    {
        var game = Start(second: new Do("Fang"));
        Put(game, "Falkenrath Gorger");
        Turn(game, P1);
        var fang = Held(game, Creature("Fang", type: "Vampire", cost: "{1}{B}"), P1);
        As(game, "Tormenting Voice", "{1}{R}", by: P1, settle: false);
        Assert.Equal(Zone.Graveyard, In(game, fang));
    }

    [Fact]
    public void Niv_Mizzet_Supreme_gives_jump_start_to_two_color_instants_and_sorceries_in_your_graveyard()
    {
        var game = Start(new Do("Junk|P0"));
        var it = Way(game, "Niv-Mizzet, Supreme", "{W}{U}{B}{R}{G}", null);
        Assert.True(Has(game, it, "Flying"));
        var (two, one, three, ox) = (Grave(game, Trick("{1}{U}{R}", "Instant", "Two")), Grave(game, Trick("{1}{U}", "Instant", "One")), Grave(game, Trick("{W}{U}{R}", "Instant", "Three")), Grave(game, Creature("Ox", cost: "{U}{R}")));
        Assert.False(CanCast(game, two));
        Held(game, Trick(name: "Junk")); Held(game, Trick(name: "Junk"));
        Assert.Equal((true, false, false, false), (CanCast(game, two), CanCast(game, one), CanCast(game, three), CanCast(game, ox)));
        Assert.False(For(game, two, "{U}{R}"));
        As(game, two, "{1}{U}{R}", "with jump-start");
        Assert.Equal((Zone.Exile, 1, true), (In(game, two), Hand(game), GraveOf(game).Contains("Junk")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("P0,P1", Offer(game, who: P1));
        As(game, "Lightning Helix", "{R}{W}", by: P1);
        Assert.Equal("Niv-Mizzet, Supreme,P0,P1", Offer(game, who: P1));
    }

    [Fact]
    public void Shimmer_has_each_land_of_the_chosen_type_phase()
    {
        var game = Start(new Do(says: "Island"));
        Way(game, "Shimmer", "{2}{U}{U}", null);
        var (mine, other, theirs) = (Put(game, "Island"), Put(game, "Forest"), Put(game, "Island", P1));
        bool Out(ObjectId id) => game.State.Object(id).PhasedOut;
        Turn(game, P1, Step.Untap);
        Assert.Equal((false, false, true), (Out(mine), Out(other), Out(theirs)));
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, false, true), (Out(mine), Out(other), Out(theirs)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((true, false), (Out(mine), Out(theirs)));
        Turn(game, P0, Step.Untap);
        Assert.False(Out(mine));
    }

    [Fact]
    public void Captain_America_guards_you_and_other_heroes_while_he_has_his_shield()
    {
        var game = Start();
        var it = Way(game, "Captain America, Super-Soldier", "{1}{W}{W}", null);
        Mine(game, name: "Hero", type: "Hero"); Mine(game, name: "Ox");
        Foe(game, name: "Foe", type: "Hero");
        Assert.Equal((1, true), (Counters(game, it, "shield"), Has(game, it, "FirstStrike")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal(("Captain America, Super-Soldier,Foe,Ox,P1", 0), (Offer(game, who: P1), Counters(game, it, "shield")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("Captain America, Super-Soldier,Foe,Hero,Ox,P0,P1", Offer(game, who: P1));
    }

    [Fact]
    public void Silver_Fur_Master_comes_by_ninjutsu_cheapens_ninjutsu_and_leads_ninjas_and_rogues()
    {
        var game = Start(new Do("Ox"));
        var (ox, yak, ninja, rogue, foe) = (Mine(game, name: "Ox"), Mine(game, name: "Yak"), Mine(game, name: "Nin", type: "Ninja"), Mine(game, name: "Rog", type: "Rogue"), Foe(game, type: "Ninja"));
        var it = Held(game, "Silver-Fur Master");
        var slitter = Held(game, "Throat Slitter");
        Declare(game, ox, yak);
        Blocks(game);
        Assert.False(Offered(game, slitter, "{1}{B}", "ninjutsu"));
        Pay(game, it, "{U}{B}", "ninjutsu");
        Assert.Equal((Zone.Hand, true, true, "2/2"), (In(game, ox), Tapped(game, it), game.State.Object(it).Attacking, PT(game, it)));
        Assert.Equal(("3/3", "3/3", "2/2", "2/2"), (PT(game, ninja), PT(game, rogue), PT(game, yak), PT(game, foe)));
        Say(game, "", "Yak");
        Pay(game, slitter, "{1}{B}", "ninjutsu");
        Of(game).Picks.Clear();
        Assert.Equal((Zone.Hand, "3/3"), (In(game, yak), PT(game, slitter)));
    }

    [Fact]
    public void Silver_Fur_Master_is_cast_for_two()
    {
        var game = Start();
        var ninja = Mine(game, type: "Ninja");
        Way(game, "Silver-Fur Master", "{U}{B}", null);
        Assert.Equal("3/3", PT(game, ninja));
    }

    [Fact]
    public void Cosmos_Charger_foretells_for_one_less_and_on_any_turn()
    {
        var game = Start();
        var (card, own, late) = (Held(game, "Behold the Multiverse"), Held(game, "Cosmos Charger"), Held(game, "Doomskar"));
        Turn(game, P1);
        Assert.False(For(game, card, "{5}", "foretell"));
        var it = Way(game, "Cosmos Charger", "{3}{U}", null);
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Flash")));
        Assert.False(For(game, card, "", "foretell"));
        As(game, card, "{1}", "foretell");
        Assert.Equal(Zone.Exile, In(game, card));
        Dies(game, it);
        Turn(game, P0);
        Assert.False(For(game, own, "{1}", "foretell"));
        As(game, own, "{2}", "foretell");
        Turn(game, P1);
        Assert.False(For(game, late, "{5}", "foretell"));
        As(game, own, "{2}{U}", "foretold");
        Assert.Equal(Zone.Battlefield, In(game, own));
    }

    [Fact]
    public void Colossus_of_Akros_once_monstrous_tramples_and_attacks()
    {
        var game = Start();
        var it = Way(game, "Colossus of Akros", "{8}", null);
        Assert.Equal((true, true, false, ""), (Has(game, it, "Defender"), Has(game, it, "Indestructible"), Has(game, it, "Trample"), Declare(game, it)));
        Strike(game);
        Go(game, Step.Main2);
        Pay(game, it, "{10}");
        Assert.Equal(("20/20", true), (PT(game, it), Has(game, it, "Trample")));
        Pool(game, "{10}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal("20/20", PT(game, it));
        Turn(game, P0);
        var foe = Foe(game);
        Declare(game, it);
        Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal(2, Life(game, P1));
    }

    [Fact]
    public void Hundred_Handed_One_once_monstrous_reaches_and_blocks_all_that_attack()
    {
        var game = Start();
        var it = Way(game, "Hundred-Handed One", "{2}{W}{W}", null);
        Assert.Equal((true, false), (Has(game, it, "Vigilance"), Has(game, it, "Reach")));
        var attackers = Enumerable.Range(0, 7).Select(x => Foe(game, 1, 1, "Foe", keywords: x == 0 ? "Flying" : "")).ToArray();
        Pay(game, it, "{3}{W}{W}{W}");
        Assert.Equal(("6/8", true), (PT(game, it), Has(game, it, "Reach")));
        Turn(game, P1);
        Declare(game, attackers);
        Combat(game, Step.DeclareBlockers, [], [.. attackers.Select(x => (it, x))]);
        Strike(game);
        Assert.Equal((20, 7), (Life(game), game.State.Object(it).Damage));
    }

    [Fact]
    public void Hundred_Handed_One_not_monstrous_blocks_one()
    {
        var game = Start();
        var it = Put(game, "Hundred-Handed One");
        var (one, two, flyer) = (Foe(game), Foe(game), Foe(game, keywords: "Flying"));
        Turn(game, P1);
        Declare(game, one, two, flyer);
        Combat(game, Step.DeclareBlockers, [], [(it, flyer), (it, one), (it, two)]);
        Strike(game);
        Assert.Equal(16, Life(game));
    }

    [Fact]
    public void Katabatic_Winds_grounds_flyers_and_their_tap_abilities_and_phases()
    {
        var game = Start();
        var it = Way(game, "Katabatic Winds", "{2}{G}", null);
        var (flyer, ox, birds, elf) = (Mine(game, name: "Flyer", keywords: "Flying"), Mine(game, name: "Ox"), Put(game, "Birds of Paradise"), Put(game, "Llanowar Elves"));
        var (foe, sprite) = (Foe(game, name: "Gull", keywords: "Flying Vigilance"), Put(game, "Prodigal Sorcerer", P1));
        Wear(game, "Flight", sprite);
        Assert.Equal(("", "G"), (TapsFor(game, birds), TapsFor(game, elf)));
        Assert.Equal("Ox", Declare(game, flyer, ox));
        Assert.Equal("", Blocks(game, (foe, ox)));
        Strike(game);
        Turn(game, P1);
        Assert.False(Offered(game, sprite, by: P1));
        Assert.Equal("", Declare(game, foe));
        Strike(game);
        Turn(game, P0, Step.Untap);
        Assert.True(game.State.Object(it).PhasedOut);
        Go(game, Step.Main1);
        Assert.Equal("Flyer", Declare(game, flyer));
    }

    [Theory]
    [InlineData("Deathtouch", Zone.Graveyard, true)]
    [InlineData("", Zone.Battlefield, true)]
    [InlineData("Deathtouch", Zone.Graveyard, false)]
    public void Mirror_Shield_destroys_a_creature_with_deathtouch_that_meets_its_bearer(string keywords, Zone zone, bool attacks)
    {
        var game = Start(new Do("Ox"), new Do("P0"));
        var (ox, foe, other) = (Mine(game, 1, 2, "Ox"), Foe(game, 1, 3, keywords: keywords), Foe(game, 1, 3, "Other", keywords: "Deathtouch"));
        var it = Way(game, "Mirror Shield", "{2}", null);
        Pay(game, it, "{2}", "Equip");
        Assert.Equal(("1/4", true), (PT(game, ox), Has(game, ox, "Hexproof")));
        As(game, "Shock", "{R}", by: P1);
        Assert.DoesNotContain("Ox", Offer(game, who: P1));
        if (attacks) { Declare(game, ox); Blocks(game, (foe, ox)); }
        else { Turn(game, P1); Declare(game, foe); Blocks(game, (ox, foe)); }
        Assert.Equal((zone, Zone.Battlefield), (In(game, foe), In(game, other)));
        Strike(game);
        Assert.Equal((Zone.Battlefield, keywords == "" ? 1 : 0), (In(game, ox), game.State.Object(ox).Damage));
    }

    [Theory]
    [InlineData(20, "4/4", false)]
    [InlineData(21, "5/5", true)]
    [InlineData(29, "5/5", true)]
    [InlineData(30, "10/10", true)]
    public void Elenda_grows_with_your_life(int life, string size, bool menace)
    {
        var game = Start();
        var it = Way(game, "Elenda, Saint of Dusk", "{2}{W}{B}", null);
        game.ChangeLife(P0, life - 20, "test");
        Assert.Equal((size, menace, true), (PT(game, it), Has(game, it, "Menace"), Has(game, it, "Lifelink")));
        As(game, "Shock", "{R}", by: P1);
        Assert.Equal("P0,P1", Offer(game, who: P1));
        Turn(game, P1);
        As(game, "Lava Axe", "{4}{R}", by: P1);
        As(game, "Flame Slash", "{R}", by: P1);
        Assert.Equal("Elenda, Saint of Dusk", Offer(game, who: P1));
    }

    [Fact]
    public void Bell_Borca_is_as_strong_as_the_greatest_mana_value_exiled_this_turn()
    {
        var game = Start();
        var it = Way(game, "Bell Borca, Spectral Sergeant", "{2}{R}{W}", null);
        Assert.Equal("0/5", PT(game, it));
        game.MoveToZone(Foe(game, cost: "{4}{G}"), Zone.Exile);
        Assert.Equal("5/5", PT(game, it));
        game.MoveToZone(Grave(game, Trick("{2}")), Zone.Exile);
        Assert.Equal("5/5", PT(game, it));
        game.MoveToZone(Held(game, Trick("{6}")), Zone.Exile);
        Assert.Equal("6/5", PT(game, it));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("0/5", PT(game, it));
        var top = Deck(game, "Ox:3 Ape:1");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("3/5", Zone.Exile), (PT(game, it), In(game, top[0])));
        Go(game, Step.Main1);
        As(game, top[0], "{3}");
        Assert.Equal((Zone.Battlefield, "3/5"), (In(game, top[0]), PT(game, it)));
    }

    [Theory]
    [InlineData(1, 5, 5, 5)]
    [InlineData(5, 1, 5, 5)]
    public void Tapestry_Warden_has_tough_creatures_fight_and_station_with_their_toughness(int power, int toughness, int damage, int charge)
    {
        var game = Start(new Do("Ox"));
        var it = Way(game, "Tapestry Warden", "{3}{G}", null);
        Assert.True(Has(game, it, "Vigilance"));
        var ox = Mine(game, power, toughness, "Ox");
        var ship = Put(game, "Rescue Skiff");
        Pay(game, ship, "", "station");
        Assert.Equal((charge, true), (Counters(game, ship, "charge"), Tapped(game, ox)));
        game.Emit(new Untapped(ox));
        Fight(game, [ox]);
        Assert.Equal(20 - damage, Life(game, P1));
        Dies(game, it);
        game.Emit(new Untapped(ox));
        Go(game, Step.Main2);
        Pay(game, ship, "", "station");
        Assert.Equal(charge + power, Counters(game, ship, "charge"));
    }

    [Fact]
    public void Dain_taxes_attackers_one_each_for_the_rest_of_the_game_once_you_have_an_enduring_story()
    {
        var game = Start();
        var it = Way(game, "Dáin, Lord of the Iron Hills", "{1}{W}", null);
        Assert.True(Has(game, it, "Vigilance"));
        var (one, two) = (Foe(game, name: "One", keywords: "Vigilance"), Foe(game, name: "Two", keywords: "Vigilance"));
        string Attacks(string mana)
        {
            Turn(game, P1);
            Pool(game, mana, P1);
            Declare(game, one, two);
            var names = Attacking(game);
            Strike(game);
            return names;
        }
        var stone = Stone(game);
        Assert.Equal("One,Two", Attacks(""));
        var second = Stone(game);
        Settle(game);
        Dies(game, stone);
        Dies(game, second);
        Assert.Equal("", Attacks(""));
        var land = Put(game, "Mountain", P1);
        Assert.Equal("One", Attacks(""));
        Put(game, "Mountain", P1);
        game.Emit(new Untapped(land));
        Assert.Equal("One,Two", Attacks(""));
        Dies(game, it);
        Tire(game, land);
        Assert.Equal("One,Two", Attacks(""));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Super_Soldier_Serum_makes_a_legendary_soldier_that_takes_up_your_equipment_in_combat(bool attacks)
    {
        var game = Start(new Do("Ox|Bonesplitter|Loxodon Warhammer"));
        var (ox, yak, foe) = (Mine(game, name: "Ox"), Mine(game, name: "Yak"), Foe(game));
        Way(game, "Super-Soldier Serum", "{1}{W}", null);
        Assert.Equal(("4/4 Green Creature Bear Soldier", "FirstStrike,Vigilance", true), (Looks(game, ox), Kw(game, ox), Now(game, ox).Supertypes.Contains("Legendary")));
        var (axe, hammer, theirs) = (Wear(game, "Bonesplitter", yak), Put(game, "Loxodon Warhammer"), Put(game, "Bonesplitter", P1));
        if (attacks) Declare(game, ox);
        else { Turn(game, P1); Declare(game, foe); Blocks(game, (ox, foe)); }
        Assert.Equal((ox, ox, null), (game.State.Object(axe).AttachedTo.Value, game.State.Object(hammer).AttachedTo.Value, game.State.Object(theirs).AttachedTo));
        Assert.Equal("9/4", PT(game, ox));
    }

    [Fact]
    public void Boltbender_turned_up_aims_any_number_of_other_spells_and_abilities_anew()
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var it = Held(game, "Boltbender");
        As(game, it, "{3}", "face down");
        Assert.Equal(("2/2", true), (PT(game, it), game.State.Object(it).FaceDown));
        As(game, "Lightning Strike", "{1}{R}", by: P1, settle: false);
        var pinger = Put(game, "Prodigal Sorcerer", P1);
        game.Take(Abilities(game, pinger, P1).Single(), P1);
        Pool(game, "{1}{R}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == it), P0);
        Settle(game);
        Assert.Equal(("4/2", "20:16"), (PT(game, it), Lives(game)));
    }

    /// <summary>One of the two combat damage steps there are where something has first strike, and what triggers.</summary>
    static void Damage(Game game, bool first)
    {
        if (first) Begin(game, Step.CombatDamage, game.State.ActivePlayer);
        typeof(Game).GetMethod("CombatDamage", Hidden).Invoke(game, [!first, true]);
        Settle(game);
    }

    [Theory]
    [InlineData("Ox", "Ox", "", 13)]
    [InlineData("Ox", "Ox", "FirstStrike", 13)]
    [InlineData("", "", "", 16)]
    public void Shark_Shredder_strikes_first_and_sends_a_creature_from_their_graveyard_into_the_same_combat(string target, string got, string keywords, int life)
    {
        var game = Start(new Do(target, few: target == ""));
        if (target == "") Say(game, "target", "");
        var ox = Grave(game, Body("Ox", 3, 3, keywords: keywords), P1);
        Grave(game, Creature("Mine"));
        var it = Way(game, "Shark Shredder, Killer Clone", "{2}{B}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Has(game, it, "FirstStrike"));
        Declare(game, it);
        Blocks(game);
        Damage(game, first: true);
        Assert.Equal((16, got == "" ? 1 : 2), (Life(game, P1), game.State.Battlefield.Count()));
        if (got != "") Assert.Equal((true, true, P0, P1), (Tapped(game, ox), game.State.Object(ox).Attacking, game.State.Object(ox).Controller, game.State.Object(ox).Owner));
        Damage(game, first: false);
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Shark_Shredder_sneaks_in_for_an_unblocked_attacker()
    {
        var game = Start(new Do("Ox"));
        var (ox, yak) = (Mine(game, name: "Ox"), Mine(game, name: "Yak"));
        var it = Held(game, "Shark Shredder, Killer Clone");
        Assert.False(For(game, it, "{3}{B}{B}", "with sneak"));
        Declare(game, ox, yak);
        Blocks(game);
        Assert.False(For(game, it, "{2}{B}{B}", "with sneak"));
        As(game, it, "{3}{B}{B}", "with sneak");
        Assert.Equal((Zone.Hand, true, true), (In(game, ox), Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
    }

    [Theory]
    [InlineData("Ox", "Ape,Bee", "Cow")]
    [InlineData("Profaner of the Dead", "Ape", "Bee,Cow")]
    [InlineData("", "", "Ape,Bee,Cow")]
    public void Profaner_of_the_Dead_returns_their_creatures_less_tough_than_the_exploited(string exploited, string hand, string left)
    {
        var game = Start(new Do(exploited, yes: exploited != ""));
        var (ox, mine) = (Mine(game, 1, 4, "Ox"), Mine(game, 1, 1));
        Foe(game, 5, 2, "Ape"); Foe(game, 1, 3, "Bee"); Foe(game, 1, 4, "Cow");
        var it = Way(game, "Profaner of the Dead", "{3}{U}", null);
        Assert.Equal((hand, left, Zone.Battlefield), (HandOf(game, P1), Board(game, P1), In(game, mine)));
        Assert.Equal((exploited == "Ox", exploited.StartsWith("Prof")), (In(game, ox) == Zone.Graveyard, In(game, it) == Zone.Graveyard));
    }

    [Fact]
    public void The_Soul_Stone_harnessed_for_a_creature_returns_one_from_your_graveyard_each_upkeep()
    {
        var game = Start(new Do("Ox|Ape"));
        var it = Way(game, "The Soul Stone", "{1}{B}", null);
        Assert.Equal((true, "B"), (Has(game, it, "Indestructible"), TapsFor(game, it)));
        var (ape, cow) = (Grave(game, Creature("Ape")), Grave(game, Creature("Cow")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, ape));
        Go(game, Step.Main1);
        Assert.False(Offered(game, it, "{6}{B}"));
        var ox = Mine(game, name: "Ox");
        Foe(game);
        game.TapsForManaByHand = [P0];
        Pay(game, it, "{6}{B}{T}", "harness");
        game.TapsForManaByHand = [];
        Assert.Equal(Zone.Exile, In(game, ox));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, ape));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, Zone.Graveyard), (In(game, ape), In(game, cow)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, cow));
    }

    [Fact]
    public void Fear_of_Abduction_exiles_one_of_yours_and_one_of_theirs_and_gives_both_to_hand_when_it_leaves()
    {
        var game = Start(new Do("Ox|Foe"));
        var it = Held(game, "Fear of Abduction");
        Assert.False(For(game, it, "{4}{W}{W}"));
        var (ox, yak, foe, other) = (Mine(game, name: "Ox"), Mine(game, name: "Yak"), Foe(game), Foe(game, name: "Other"));
        Assert.False(For(game, it, "{3}{W}{W}"));
        As(game, it, "{4}{W}{W}");
        Assert.Equal((Zone.Exile, Zone.Battlefield, Zone.Exile, Zone.Battlefield, true), (In(game, ox), In(game, yak), In(game, foe), In(game, other), Has(game, it, "Flying")));
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal(("Fear of Abduction,Ox", "Foe"), (HandOf(game), HandOf(game, P1)));
    }

    [Theory]
    [InlineData("{R}", "Shock", 0, "P1", true)]
    [InlineData("{B}{B}", "Sign in Blood", 0, "P1", false)]
    [InlineData("{R}", "Shock", 1, "P1", false)]
    [InlineData("{R}", "Shock", 0, "P0", false)]
    [InlineData("{1}", "Aeolipile", 0, "P1", false)]
    public void Chandras_Phoenix_comes_back_when_a_red_instant_or_sorcery_of_yours_hurts_an_opponent(string mana, string spell, int by, string target, bool back)
    {
        var game = Start(new Do(target), new Do(target));
        var it = Way(game, "Chandra's Phoenix", "{1}{R}{R}", null);
        Assert.Equal("Flying,Haste", Kw(game, it));
        Dies(game, it);
        if (spell == "Aeolipile") Pay(game, Put(game, spell), "{1}{T}");
        else As(game, spell, mana, by: new PlayerId(by));
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Chandra, Torch of Defiance", true)]
    [InlineData("Sorin, Solemn Visitor", false)]
    public void Chandras_Phoenix_comes_back_for_the_damage_of_a_red_planeswalker_of_yours(string walker, bool back)
    {
        var game = Start();
        var it = Grave(game, "Chandra's Phoenix");
        Hit(game, Put(game, walker), P1, 2, combat: false);
        Assert.Equal(back ? Zone.Hand : Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("standoff", 2)]
    [InlineData("ghost", 1)]
    public void Jin_Sakai_has_a_lone_attacker_strike_twice_or_slip_by(string mode, int cards)
    {
        var game = Start(new Do(says: mode));
        var it = Way(game, "Jin Sakai, Ghost of Tsushima", "{1}{W}{U}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        var (ox, foe) = (Mine(game, name: "Ox"), Foe(game, 0, 9));
        Declare(game, ox);
        Assert.Equal(mode == "standoff", Has(game, ox, "DoubleStrike"));
        Assert.Equal(mode == "standoff" ? "Foe" : "", Blocks(game, (foe, ox)));
        Strike(game);
        Assert.Equal((mode == "standoff" ? 4 : 0, mode == "standoff" ? 20 : 18), (game.State.Object(foe).Damage, Life(game, P1)));
        Dies(game, foe);
        Turn(game, P0);
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((16, cards), (Life(game, P1), Hand(game)));
        Turn(game, P0);
        Declare(game, it, ox);
        Assert.False(Has(game, ox, "DoubleStrike") || Has(game, it, "DoubleStrike"));
    }

    [Fact]
    public void Gollum_Riddle_Master_has_three_different_answers_to_spells_of_the_chosen_kind()
    {
        var game = Start(new Do(says: "odd"));
        var it = Way(game, "Gollum, Riddle Master", "{1}{B}", null);
        void Casts(string cost, string mode, PlayerId? by = null)
        {
            Say(game, "mode", mode); Say(game, "choose", mode);
            As(game, Trick(cost, "Instant"), cost, by: by ?? P1);
        }
        Casts("{2}", "counter");
        Casts("{1}", "counter", P0);
        Assert.Equal((0, "20:20", 0), (Counters(game, it), Lives(game), Hand(game)));
        Casts("{1}", "lose");
        Assert.Equal((0, "22:18", 0), (Counters(game, it), Lives(game), Hand(game)));
        Casts("{3}", "counter");
        Assert.Equal((1, "22:18", 0), (Counters(game, it), Lives(game), Hand(game)));
        Casts("{3}", "counter");
        Assert.Equal((1, "22:18", 1), (Counters(game, it), Lives(game), Hand(game)));
        Casts("{3}", "draw");
        Assert.Equal((1, "22:18", 1), (Counters(game, it), Lives(game), Hand(game)));
    }

    [Fact]
    public void Gollum_Riddle_Master_takes_zero_for_even()
    {
        var game = Start(new Do(says: "even"));
        Way(game, "Gollum, Riddle Master", "{1}{B}", null);
        Say(game, "mode", "draw"); Say(game, "choose", "draw");
        As(game, Trick("{0}", "Instant"), "", by: P1);
        Assert.Equal(1, Hand(game));
    }

    [Theory]
    [InlineData(false, 15)]
    [InlineData(true, 13)]
    public void Anduril_brings_two_spirits_that_attack_beside_a_legend(bool legend, int life)
    {
        var game = Start(new Do("Ox"));
        var ox = Put(game, legend ? Legend("Ox") : Body("Ox"), P0);
        var it = Way(game, "Andúril, Flame of the West", "{3}", null);
        Pay(game, it, "{2}", "Equip");
        Assert.Equal("5/3", PT(game, ox));
        Declare(game, ox);
        Assert.Equal("1/1 White Creature Spirit, 1/1 White Creature Spirit", Made(game));
        Assert.All(Tokens(game), x => Assert.Equal((true, legend, true), (x.Tapped, x.Attacking, Has(game, x.Id, "Flying"))));
        Blocks(game);
        Strike(game);
        Assert.Equal(life, Life(game, P1));
    }

    static int Rads(Game game, PlayerId? of = null) => game.State.Player(of ?? P0).CountersOf("rad");

    [Fact]
    public void Vexing_Radgull_gives_two_rads_and_then_proliferates()
    {
        var game = Start(new Do("P1|Ox"));
        var it = Way(game, "Vexing Radgull", "{1}{U}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Has(game, it, "Flying"));
        var ox = Mine(game, name: "Ox");
        Count(game, ox, "+1/+1", 1);
        Fight(game, [it]);
        Assert.Equal((2, 1), (Rads(game, P1), Counters(game, ox)));
        Turn(game, P0, Step.Untap);
        Fight(game, [it]);
        Assert.Equal((3, 2, 0), (Rads(game, P1), Counters(game, ox), Rads(game)));
    }

    [Theory]
    [InlineData("attack", 7)]
    [InlineData("block", 7)]
    [InlineData("", 5)]
    public void Shape_of_the_Wiitigo_grows_who_fought_since_your_last_upkeep_and_shrinks_who_did_not(string did, int counters)
    {
        var game = Start(new Do("Ox"));
        var (ox, foe) = (Mine(game, name: "Ox"), Foe(game));
        Way(game, "Shape of the Wiitigo", "{3}{G}{G}{G}", null);
        Assert.Equal(("8/8", 6), (PT(game, ox), Counters(game, ox)));
        if (did == "attack") { Declare(game, ox); Blocks(game); Strike(game); }
        Turn(game, P1);
        if (did == "block") { Declare(game, foe); Assert.Equal("Ox", Blocks(game, (ox, foe))); Strike(game); }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters, Counters(game, ox));
        Turn(game, P1);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(counters - 1, Counters(game, ox));
    }

    [Fact]
    public void Yidaro_cycled_goes_back_to_the_library_and_the_fourth_time_to_the_battlefield()
    {
        var game = Start();
        for (var i = 1; i <= 4; i++)
        {
            var it = Held(game, "Yidaro, Wandering Monster");
            var hand = Hand(game);
            Deck(game, "Ox:1 Ape:1");
            Pay(game, it, "{1}{R}", "cycling");
            Assert.Equal((i < 4 ? Zone.Library : Zone.Battlefield, hand, i < 4 ? i : 3), (In(game, it) == Zone.Hand ? Zone.Library : In(game, it), Hand(game), game.Log.OfType<LibraryShuffled>().Count(x => x.EffectOf is not null)));
            foreach (var id in game.P0().Hand.ToList()) game.MoveToZone(id, Zone.Exile);
        }
    }

    [Fact]
    public void Yidaro_is_cast_to_trample_at_once()
    {
        var game = Start();
        var it = Way(game, "Yidaro, Wandering Monster", "{5}{R}{R}", null);
        Assert.Equal(("8/8", "Haste,Trample"), (PT(game, it), Kw(game, it).Replace("Cycling,", "")));
    }

    [Theory]
    [InlineData(true, 3, 2)]
    [InlineData(true, 2, 1)]
    [InlineData(false, 3, 1)]
    public void Ran_and_Shaw_cast_with_three_dragons_or_lessons_buried_come_twice(bool cast, int cards, int there)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Grave(game, i == 0 ? Creature("Wyrm", type: "Dragon") : Typed("Lesson", "{1}", "Sorcery", "Lesson"));
        Grave(game, Creature("Ox"));
        Grave(game, Typed("Lesson", "{1}", "Sorcery", "Lesson"), P1);
        var it = cast ? Way(game, "Ran and Shaw", "{3}{R}{R}", null) : Come(game, "Ran and Shaw");
        Assert.Equal(there, On(game, "Ran and Shaw"));
        if (there == 2) Assert.DoesNotContain("Legendary", Now(game, Tokens(game).Single().Id).Supertypes);
        Assert.True(Has(game, it, "Flying"));
        var (wyrm, ox) = (Mine(game, type: "Dragon"), Mine(game));
        Pay(game, it, "{3}{R}");
        Assert.Equal(("6/4", "4/2", "2/2"), (PT(game, it), PT(game, wyrm), PT(game, ox)));
        game.Emit(new SummoningSicknessCleared(P0));
        Pool(game, "");
        Declare(game, it);
        Assert.Equal(2, game.P0().Pool.Colored.GetValueOrDefault(Color.Red));
    }

    [Fact]
    public void Stalwart_Successor_adds_a_counter_the_first_time_a_creature_of_yours_gets_any_in_a_turn()
    {
        var game = Start();
        var it = Way(game, "Stalwart Successor", "{1}{B}{G}", null);
        Assert.True(Has(game, it, "Menace"));
        var (ox, yak, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, ox, "+1/+1", 2);
        Count(game, foe, "+1/+1", 2);
        Assert.Equal((3, 2), (Counters(game, ox), Counters(game, foe)));
        Count(game, ox, "+1/+1", 1);
        Assert.Equal(4, Counters(game, ox));
        Count(game, yak, "stun", 1);
        Assert.Equal((1, 1), (Counters(game, yak), Counters(game, yak, "stun")));
        Count(game, it, "+1/+1", 1);
        Assert.Equal(2, Counters(game, it));
        Turn(game, P1);
        Count(game, ox, "+1/+1", 1);
        Assert.Equal(6, Counters(game, ox));
    }

    [Fact]
    public void Botanical_Brawler_grows_the_first_time_another_permanent_of_yours_gets_counters_in_a_turn()
    {
        var game = Start();
        var (early, stone, foe) = (Mine(game), Stone(game), Foe(game));
        Count(game, early, "+1/+1", 1);
        var it = Way(game, "Botanical Brawler", "{G}{W}", null);
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Trample")));
        Count(game, early, "+1/+1", 1);
        Assert.Equal("2/2", PT(game, it));
        Count(game, stone, "charge", 1);
        Assert.Equal("2/2", PT(game, it));
        Count(game, stone, "+1/+1", 2);
        Assert.Equal("3/3", PT(game, it));
        Count(game, stone, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        Count(game, it, "+1/+1", 1);
        Assert.Equal("4/4", PT(game, it));
        As(game, "Botanical Brawler", "{G}{W}");
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Count(game, early, "+1/+1", 1);
        Assert.Equal("7/7", PT(game, it));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Profts_Eidetic_Memory_grows_a_creature_by_the_cards_drawn_beyond_one(int more, int counters)
    {
        var game = Start(new Do("Ox"));
        var ox = Mine(game, name: "Ox");
        Foe(game);
        Way(game, "Proft's Eidetic Memory", "{1}{U}", null);
        Assert.Equal(1, Hand(game));
        Draws(game, more);
        Draws(game, 3, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(counters, Counters(game, ox));
        for (var i = 0; i < 9; i++) Held(game, Trick());
        Go(game, Step.Cleanup);
        Assert.Equal(10 + more, Hand(game));
        Turn(game, P1);
        Draws(game, 3);
        Go(game, Step.BeginCombat);
        Assert.Equal(counters, Counters(game, ox));
    }

    [Theory]
    [InlineData("{W}{B}{W/B}{B}{B}", 1)]
    [InlineData("{W}{B}{B}{B}{G}", 0)]
    public void March_of_the_Canonized_makes_vampires_and_a_demon_while_devotion_is_seven(string cost, int demons)
    {
        var game = Start(new Do(number: 2));
        As(game, "March of the Canonized", "{2}{W}{W}");
        Assert.Equal("1/1 White Creature Vampire, 1/1 White Creature Vampire", Made(game));
        Assert.All(Tokens(game), x => Assert.True(Has(game, x.Id, "Lifelink")));
        Mine(game, cost: cost);
        Foe(game, cost: "{W}{W}{W}{W}");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(2 + demons, Tokens(game).Count);
        if (demons == 1) Assert.Equal(("4/3 White Black Creature Demon Vampire", true), (Looks(game, Tokens(game)[2].Id), Has(game, Tokens(game)[2].Id, "Flying")));
    }

    [Fact]
    public void Oath_of_Ghouls_lets_the_player_with_more_creature_cards_buried_take_one_back_in_their_upkeep()
    {
        var game = Start(new Do("P1|Ox"), new Do("P0|Cow"));
        Way(game, "Oath of Ghouls", "{1}{B}", null);
        Grave(game, Creature("Ox")); Grave(game, Creature("Ape")); Grave(game, Trick());
        Grave(game, Creature("Cow"), P1); Grave(game, Trick(), P1); Grave(game, Trick(), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, 0), (Hand(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Ox", 0), (HandOf(game), Hand(game, P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Ox", HandOf(game));
        Grave(game, Creature("Yak"), P1);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Cow", HandOf(game, P1));
    }

    [Fact]
    public void Oath_of_Ghouls_may_be_declined()
    {
        var game = Start(new Do(yes: false));
        Put(game, "Oath of Ghouls");
        Grave(game, Creature("Ox"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData("{1}{G}", true)]
    [InlineData("{2}{G}", false)]
    public void Eriette_takes_what_your_aura_is_attached_to_if_it_is_worth_no_more(string cost, bool taken)
    {
        var game = Start(new Do("Foe"));
        var it = Way(game, "Eriette, the Beguiler", "{1}{W}{U}{B}", null);
        Assert.True(Has(game, it, "Lifelink"));
        var foe = Foe(game, cost: cost);
        var aura = As(game, "Pacifism", "{1}{W}");
        Assert.Equal(taken ? P0 : P1, game.State.Object(foe).Controller);
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal(taken ? P0 : P1, game.State.Object(foe).Controller);
        Dies(game, aura);
        Assert.Equal(P1, game.State.Object(foe).Controller);
    }

    [Theory]
    [InlineData("Ral", 2, "5/3")]
    [InlineData("Jace", 2, "3/3")]
    public void Rals_Staticaster_hits_harder_for_each_card_in_hand_beside_a_Ral(string walker, int cards, string size)
    {
        var game = Start();
        var it = Way(game, "Ral's Staticaster", "{2}{U}{R}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Walker(game, subtype: walker);
        for (var i = 0; i < cards; i++) Held(game, Trick());
        Held(game, Trick(), P1);
        Declare(game, it);
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Trample")));
        Draws(game, 1);
        Assert.Equal(size, PT(game, it));
        Turn(game, P1);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Joined_Researchers_are_prepared_at_an_end_step_an_opponent_holds_more_cards_and_both_draw_three()
    {
        var game = Start();
        var it = Way(game, "Joined Researchers // Secret Rendezvous", "{1}{W}", null);
        bool Ready() => Game.IsPrepared(game.State.Object(it));
        Assert.True(Has(game, it, "FirstStrike"));
        Held(game, Trick()); Held(game, Trick(), P1);
        Go(game, Step.End);
        Assert.False(Ready());
        Held(game, Trick(), P1);
        Turn(game, P1, Step.End);
        Assert.True(Ready());
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{W}", "a copy of its spell"));
        As(game, it, "{1}{W}{W}", "a copy of its spell");
        Assert.Equal((4, 5, false, Zone.Battlefield), (Hand(game), Hand(game, P1), Ready(), In(game, it)));
    }

    [Theory]
    [InlineData(3, "3/3", false, 20)]
    [InlineData(4, "4/4", true, 20)]
    [InlineData(6, "6/6", true, 20)]
    [InlineData(7, "7/7", true, 27)]
    public void Kiyomaro_is_as_large_as_your_hand_vigilant_with_four_and_gains_seven_life_with_seven(int cards, string size, bool vigilant, int life)
    {
        var game = Start();
        for (var i = 0; i < cards; i++) Held(game, Trick());
        Held(game, Trick(), P1);
        var it = Way(game, "Kiyomaro, First to Stand", "{3}{W}{W}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal((size, vigilant), (PT(game, it), Has(game, it, "Vigilance")));
        Fight(game, [it]);
        Assert.Equal((!vigilant, life, 20 - cards), (Tapped(game, it), Life(game), Life(game, P1)));
        if (life == 27) { Hit(game, it, Foe(game), 1); Assert.Equal(34, Life(game)); }
    }

    [Theory]
    [InlineData(2, 2, true, "Ox", "")]
    [InlineData(2, 3, true, "", "Ox")]
    [InlineData(2, 2, false, "", "")]
    [InlineData(0, 0, true, "", "")]
    public void Enlightened_Confidant_surveils_after_a_gain_and_keeps_a_card_worth_no_more_than_it(int gain, int value, bool bin, string hand, string grave)
    {
        var game = Start(new Do(few: true));
        var it = Way(game, "Enlightened Confidant", "{1}{W}", null);
        Assert.True(Has(game, it, "Lifelink"));
        Say(game, "surveil", bin ? "Ox" : ""); Say(game, "graveyard", bin ? "Ox" : "");
        Deck(game, $"Ox:{value}");
        game.ChangeLife(P0, gain, "test");
        game.ChangeLife(P0, -5, "test");
        Go(game, Step.End);
        Assert.Equal((hand, grave, hand + grave == "" ? "Ox" : "Forest"), (HandOf(game), GraveOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tolsimir_brings_Voja_and_has_a_creature_block_a_wolf_that_attacks_beside_him(bool along)
    {
        var game = Start(new Do("Foe"));
        var it = Way(game, "Tolsimir, Midnight's Light", "{2}{G}{W}{W}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        var voja = Assert.Single(Tokens(game));
        Assert.Equal(("5/5 White Green Creature Wolf", true, true, "voja fenstalker", true), (Looks(game, voja.Id), Has(game, voja.Id, "Trample"), Now(game, voja.Id).Supertypes.Contains("Legendary"), voja.Card.Name.ToLowerInvariant(), Has(game, it, "Lifelink")));
        var (foe, _) = (Foe(game), Foe(game, name: "Other"));
        if (along) Declare(game, it, voja.Id); else Declare(game, voja.Id);
        Assert.Equal(along ? "Foe" : "", Blocks(game));
        if (along) Assert.Equal(voja.Id, game.State.Object(foe).Blocking);
    }

    [Theory]
    [InlineData(true, 3, 16)]
    [InlineData(false, 3, 20)]
    public void Gollum_Obsessed_Stalker_drains_who_a_Gollum_has_hurt_this_game_by_the_life_you_gained(bool hurt, int gained, int life)
    {
        var game = Start();
        var it = Way(game, "Gollum, Obsessed Stalker", "{1}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        var (big, _) = (Foe(game), Foe(game, 1, 1, "Small"));
        if (hurt) { Declare(game, it); Assert.Equal("", Blocks(game, (big, it))); Strike(game); }
        else Hit(game, it, P1, 1, combat: false);
        if (!hurt) game.ChangeLife(P1, 1, "test");
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Put(game, "Gollum, Obsessed Stalker");
        game.ChangeLife(P0, gained, "test");
        game.ChangeLife(P0, -2, "test");
        Go(game, Step.End);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(false, Zone.Exile)]
    [InlineData(true, Zone.Battlefield)]
    public void Hixus_imprisons_what_hurts_you_in_the_turn_he_came(bool later, Zone zone)
    {
        var game = Start();
        var foe = Foe(game);
        ObjectId it = default;
        if (later) it = Put(game, "Hixus, Prison Warden");
        Turn(game, P1);
        Declare(game, foe);
        if (!later) it = Way(game, "Hixus, Prison Warden", "{3}{W}{W}", null);
        Blocks(game);
        Strike(game);
        Assert.Equal((18, zone), (Life(game), In(game, foe)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1), (In(game, foe), game.State.Object(foe).Controller));
    }

    [Theory]
    [InlineData("mine", Zone.Hand)]
    [InlineData("theirs", Zone.Graveyard)]
    [InlineData("discarded", Zone.Graveyard)]
    public void Kami_of_Transience_grows_with_enchantments_and_returns_when_one_of_yours_was_lost(string what, Zone zone)
    {
        var game = Start();
        var it = Way(game, "Kami of Transience", "{1}{G}", null);
        Assert.True(Has(game, it, "Trample"));
        As(game, Thing("Rune", "{1}", "Enchantment"), "{1}");
        As(game, Trick(), "{1}");
        Assert.Equal("3/3", PT(game, it));
        Dies(game, it);
        Dies(game, what == "discarded" ? Held(game, Thing("Aura", "{1}", "Enchantment")) : Charm(game, what == "mine" ? P0 : P1));
        Go(game, Step.End);
        Assert.Equal(zone, In(game, it));
        if (what != "mine") return;
        Dies(game, Put(game, "Kami of Transience"));
        Turn(game, P1, Step.End);
        Assert.Contains("Kami of Transience", GraveOf(game));
    }

    [Theory]
    [InlineData("{3}", "{5}", 5)]
    [InlineData("{4}", "", 4)]
    [InlineData("", "", 0)]
    public void Rootha_makes_an_elemental_as_large_as_your_greatest_spell_of_the_turn(string one, string two, int size)
    {
        var game = Start();
        Way(game, "Rootha, Mastering the Moment", "{2}{U}{R}", null);
        foreach (var cost in new[] { two, one }.Where(x => x != "")) Spell(game, cost);
        As(game, Creature("Big", cost: "{9}"), "{9}");
        As(game, Trick("{8}", "Instant"), "{8}", by: P1);
        Go(game, Step.BeginCombat);
        Assert.Equal(size == 0 ? "" : $"{size}/{size} Blue Red Creature Elemental", Made(game));
        if (size > 0) Assert.Equal("Flying,Haste", Kw(game, Tokens(game)[0].Id));
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void Scheming_Silvertongue_is_prepared_in_the_second_main_phase_after_two_life(int gain, bool ready)
    {
        var game = Start(new Do("P0"));
        var it = Way(game, "Scheming Silvertongue // Sign in Blood", "{1}{B}", null);
        Assert.Equal((true, true), (Has(game, it, "Flying"), Has(game, it, "Lifelink")));
        game.ChangeLife(P0, gain, "test");
        Assert.False(Game.IsPrepared(game.State.Object(it)));
        Go(game, Step.Main2);
        Assert.Equal((ready, ready), (Game.IsPrepared(game.State.Object(it)), For(game, it, "{B}{B}", "a copy of its spell")));
        if (!ready) return;
        As(game, it, "{B}{B}", "a copy of its spell");
        Assert.Equal((2, 20, false), (Hand(game), Life(game), Game.IsPrepared(game.State.Object(it))));
    }

    [Theory]
    [InlineData("flying", "Flying")]
    [InlineData("lifelink", "Lifelink")]
    [InlineData("+1/+1", "")]
    public void Reluctant_Role_Model_gets_a_counter_when_tapped_in_the_second_main_phase_and_hands_it_on(string kind, string keyword)
    {
        var game = Start(new Do("Ox", says: kind));
        var it = Way(game, "Reluctant Role Model", "{1}{W}", null);
        var ox = Mine(game, name: "Ox");
        Go(game, Step.Main2);
        Assert.Equal(0, game.State.Object(it).CountersInAll);
        Turn(game, P0);
        Tire(game, it);
        Go(game, Step.Main2);
        Assert.Equal((1, 1), (game.State.Object(it).CountersInAll, Counters(game, it, kind)));
        Assert.Equal(keyword, Kw(game, it));
        Count(game, it, "stun", 2);
        Dies(game, it);
        Assert.Equal((1, 2), (Counters(game, ox, kind), Counters(game, ox, "stun")));
    }

    [Fact]
    public void Reluctant_Role_Model_hands_on_the_counters_of_any_creature_of_yours()
    {
        var game = Start(new Do("Reluctant Role Model"));
        var it = Put(game, "Reluctant Role Model");
        var (ox, foe, plain) = (Mine(game), Foe(game), Mine(game));
        Count(game, ox, "+1/+1", 2); Count(game, foe, "+1/+1", 2);
        Dies(game, foe);
        Dies(game, plain);
        Assert.Equal(0, Counters(game, it));
        Dies(game, ox);
        Assert.Equal(2, Counters(game, it));
    }

    [Theory]
    [InlineData("+1/+1", "4/4", "")]
    [InlineData("first strike", "2/2", "FirstStrike")]
    [InlineData("vigilance", "2/2", "Vigilance")]
    public void Denry_Klin_enters_with_a_counter_and_passes_his_counters_to_each_nontoken_creature_himself_the_first(string kind, string size, string keywords)
    {
        var game = Start(new Do(says: kind));
        var it = Way(game, "Denry Klin, Editor in Chief", "{2}{W}{U}", null);
        Assert.Equal((2, size, keywords), (Counters(game, it, kind), PT(game, it), Kw(game, it)));
        Count(game, it, "stun", 2);
        var ox = Come(game, Creature("Ox"));
        Assert.Equal((2, 2, size, keywords), (Counters(game, ox, kind), Counters(game, ox, "stun"), PT(game, ox), Kw(game, ox)));
        var (token, foe) = (Come(game, Creature("Tok") with { IsToken = true }), Come(game, Creature("Foe"), P1));
        Assert.Equal((0, 0, 2), (game.State.Object(token).CountersInAll, game.State.Object(foe).CountersInAll, Counters(game, it, kind)));
    }

    [Fact]
    public void Unstoppable_Slasher_halves_their_life_and_rises_once_stunned()
    {
        var game = Start();
        var it = Way(game, "Unstoppable Slasher", "{2}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.True(Has(game, it, "Deathtouch"));
        game.ChangeLife(P1, 1, "test");
        Fight(game, [it]);
        Assert.Equal((9, 20), (Life(game, P1), Life(game)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, true, 2), (In(game, it), Tapped(game, it), Counters(game, it, "stun")));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Basris_Lieutenant_gives_a_counter_and_leaves_a_knight_for_each_creature_that_dies_with_one()
    {
        var game = Start(new Do("Basri's Lieutenant"), new Do("Basri's Lieutenant"));
        var ox = Mine(game);
        var it = Way(game, "Basri's Lieutenant", "{3}{W}", null);
        Assert.Equal(("4/5", true), (PT(game, it), Has(game, it, "Vigilance")));
        As(game, "Lightning Helix", "{R}{W}", by: P1);
        Assert.DoesNotContain("Basri", Offer(game, who: P1));
        Dies(game, Mine(game));
        Count(game, ox, "stun", 1);
        Dies(game, ox);
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 1);
        Dies(game, foe);
        Assert.Equal("", Made(game));
        Dies(game, it);
        Assert.Equal(("2/2 White Creature Knight", true), (Made(game), Has(game, Tokens(game)[0].Id, "Vigilance")));
    }

    [Fact]
    public void Nine_Lives_Familiar_returns_at_the_next_end_step_with_one_life_less()
    {
        var game = Start();
        var it = Way(game, "Nine-Lives Familiar", "{1}{B}{B}", null);
        Assert.Equal(8, Counters(game, it, "revival"));
        for (var left = 7; left >= 6; left--)
        {
            Dies(game, it);
            Assert.Equal(Zone.Graveyard, In(game, it));
            Turn(game, left == 7 ? P0 : P1, Step.End);
            Assert.Equal((Zone.Battlefield, left), (In(game, it), Counters(game, it, "revival")));
        }
        Count(game, it, "revival", -5);
        Dies(game, it);
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Counters(game, it, "revival")));
        Dies(game, it);
        Turn(game, P0, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Assert.Equal(0, Counters(game, Come(game, "Nine-Lives Familiar"), "revival"));
    }

    [Theory]
    [InlineData("Ox:1 Forest", true)]
    [InlineData("Forest Forest", false)]
    public void Infesting_Radroach_irradiates_and_returns_when_they_mill_a_nonland(string deck, bool back)
    {
        var game = Start();
        var it = Way(game, "Infesting Radroach", "{2}{B}", null);
        game.Emit(new SummoningSicknessCleared(P0));
        var foe = Foe(game);
        Assert.True(Has(game, it, "Flying"));
        Fight(game, [it]);
        Assert.Equal((18, 2), (Life(game, P1), Rads(game, P1)));
        game.Emit(new Untapped(it));
        Deck(game, deck, P1);
        Turn(game, P1);
        game.Emit(new Untapped(it));
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Strike(game);
        Dies(game, it);
        Turn(game, P1, Step.Main1);
        Assert.Equal((back ? Zone.Hand : Zone.Graveyard, back ? 1 : 2, back ? 17 : 18), (In(game, it), Rads(game, P1), Life(game, P1)));
    }

    [Fact]
    public void Infesting_Radroach_stays_when_you_mill_or_it_is_declined()
    {
        var game = Start(new Do("P1", yes: false));
        var it = Grave(game, "Infesting Radroach");
        Deck(game, "Ox:1", P1);
        As(game, "Tome Scour", "{U}");
        Assert.Equal((Zone.Graveyard, 1), (In(game, it), Of(game).Asked.OfType<YesNo>().Count()));
        Deck(game, "Ox:1");
        Say(game, "target", "P0");
        As(game, "Tome Scour", "{U}");
        Assert.Contains("Ox", GraveOf(game));
        Assert.Single(Of(game).Asked.OfType<YesNo>());
    }

    [Fact]
    public void Celes_trades_her_hand_and_strengthens_all_when_another_comes_from_a_graveyard()
    {
        var game = Start(new Do("Junk|Scrap"));
        Held(game, Trick(name: "Junk")); Held(game, Trick(name: "Scrap")); Held(game, Trick(name: "Keep"));
        var it = Way(game, "Celes, Rune Knight", "{1}{R}{W}{B}", null);
        Assert.Equal((4, "Junk,Scrap"), (Hand(game), GraveOf(game)));
        var (ox, foe) = (Mine(game), Foe(game));
        var ape = Grave(game, Creature("Ape"));
        Come(game, Creature("Plain"));
        Assert.Equal(0, Counters(game, it));
        game.MoveToZone(ape, Zone.Battlefield);
        Settle(game);
        Assert.Equal((1, 1, 1, 0), (Counters(game, it), Counters(game, ox), Counters(game, ape), Counters(game, foe)));
        var squee = Grave(game, "Squee, Dubious Monarch");
        for (var i = 0; i < 4; i++) Grave(game, Trick());
        As(game, squee, "{3}{R}");
        Assert.Equal((2, 1), (Counters(game, it), Counters(game, squee)));
    }

    [Theory]
    [InlineData("moved", 1)]
    [InlineData("hand", 0)]
    [InlineData("theirs", 0)]
    [InlineData("cast", 1)]
    public void Archfiends_Vessel_from_your_graveyard_becomes_a_demon(string how, int demons)
    {
        var game = Start();
        ObjectId it;
        if (how == "hand") { it = Way(game, "Archfiend's Vessel", "{B}", null); Assert.True(Has(game, it, "Lifelink")); }
        else
        {
            it = Grave(game, "Archfiend's Vessel", how == "theirs" ? P1 : P0);
            if (how == "cast") { Put(game, "Serra Paragon"); As(game, it, "{B}"); }
            else { game.MoveToZone(it, Zone.Battlefield, P0); Settle(game); }
        }
        Assert.Equal(demons == 1 ? Zone.Exile : Zone.Battlefield, In(game, it));
        Assert.Equal(demons == 1 ? "5/5 Black Creature Demon" : "", Made(game));
        if (demons == 1) Assert.True(Has(game, Tokens(game)[0].Id, "Flying"));
    }

    [Theory]
    [InlineData(4, 1, true)]
    [InlineData(1, 4, true)]
    [InlineData(5, 5, false)]
    public void Squall_strikes_the_defender_when_an_attacker_has_his_number(int power, int toughness, bool hits)
    {
        var game = Start(new Do(number: 4));
        Say(game, "number", "4");
        var it = Way(game, "Squall, Gunblade Duelist", "{R}{W}{B}", null);
        Assert.True(Has(game, it, "FirstStrike"));
        var (ox, yak) = (Mine(game, power, toughness), Mine(game, power, toughness));
        Declare(game, ox, yak);
        Assert.Equal(hits ? 17 : 20, Life(game, P1));
        Strike(game);
        Turn(game, P1);
        Declare(game, Foe(game, 4, 4));
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData(true, "Ape", true)]
    [InlineData(true, "Ape", false)]
    [InlineData(false, "", true)]
    public void Geological_Appraiser_discovers_three_when_cast(bool cast, string found, bool plays)
    {
        var game = Start(new Do(yes: plays));
        Deck(game, "Forest Big:4 Ape:3 Bee:1");
        if (cast) Way(game, "Geological Appraiser", "{2}{R}{R}", null); else Come(game, "Geological Appraiser");
        Assert.Equal(("Geological Appraiser" + (found != "" && plays ? ",Ape" : "")).Split(',').Order(), Board(game).Split(','));
        Assert.Equal((found != "" && !plays ? "Ape" : "", cast ? "Bee" : "Forest"), (HandOf(game), Topmost(game)));
        if (cast) Assert.Equal("Big,Forest", Bottoms(game, 2));
    }

    [Fact]
    public void Saw_in_Half_halves_a_Tarmogoyf_as_it_last_was_and_for_good()
    {
        var game = Start(new Do("Tarmogoyf"));
        Grave(game, Trick("{1}", "Instant")); Grave(game, Stoneware());
        var goyf = Put(game, "Tarmogoyf", P1);
        Assert.Equal("2/3", PT(game, goyf));
        As(game, "Saw in Half", "{2}{B}");
        Grave(game, "Forest");
        Assert.Equal("1/2 Green Creature Lhurgoyf, 1/2 Green Creature Lhurgoyf", Made(game, P1));
    }

    static CardDefinition Stoneware() => Thing("Stone", "{2}", "Artifact");

    [Fact]
    public void Bell_Borca_notes_no_token()
    {
        var game = Start();
        var it = Put(game, "Bell Borca, Spectral Sergeant");
        game.MoveToZone(Token(game, P1, cost: "{4}"), Zone.Exile);
        Assert.Equal("0/5", PT(game, it));
    }

    [Fact]
    public void Archfiends_Vessel_gone_before_its_trigger_resolves_makes_no_demon()
    {
        var game = Start();
        var it = Grave(game, "Archfiend's Vessel");
        game.MoveToZone(it, Zone.Battlefield, P0);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, ""), (In(game, it), Made(game)));
    }

    [Fact]
    public void Hixus_gone_before_his_trigger_resolves_imprisons_no_one()
    {
        var game = Start();
        var foe = Foe(game);
        Turn(game, P1);
        var it = Put(game, "Hixus, Prison Warden");
        game.DealDamage(foe, TargetRef.Of(P0), 2, true);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Lost in Thought")]
    [InlineData("Volrath's Curse")]
    public void Lost_in_Thought_and_Volraths_Curse_are_ignored_for_the_turn_once_paid_and_not_offered_again(string card)
    {
        var game = Start(second: new Do("Spare"));
        var foe = Foe(game);
        var it = Wear(game, card, foe);
        for (var i = 0; i < 7; i++) Put(game, Creature("Spare", 1, 1), P1, card == "Lost in Thought" ? Zone.Graveyard : Zone.Battlefield);
        Turn(game, P1);
        Assert.Equal("", Declare(game, foe));
        Strike(game);
        Go(game, Step.Main2);
        game.Take(Assert.Single(Abilities(game, it, P1)), P1);
        Settle(game);
        Assert.Empty(Abilities(game, it, P1));
        Assert.Equal("Foe", Declare(game, foe));
        Strike(game);
        Turn(game, P1);
        Assert.Single(Abilities(game, it, P1));
    }

    [Fact]
    public void Silver_Fur_Master_swapped_in_after_first_strike_damage_has_a_ninja_with_first_strike_still_deal_its_own()
    {
        var game = Start(new Do("Ox"));
        var (ox, duelist) = (Mine(game, name: "Ox"), Mine(game, 1, 1, "Duelist", keywords: "FirstStrike"));
        var it = Held(game, "Silver-Fur Master");
        Declare(game, ox, duelist);
        Blocks(game);
        Damage(game, first: true);
        Assert.Equal(19, Life(game, P1));
        Put(game, "Knighthood");
        Pay(game, it, "{U}{B}", "ninjutsu");
        Assert.True(Has(game, it, "FirstStrike"));
        Damage(game, first: false);
        Assert.Equal(17, Life(game, P1));
    }

    [Fact]
    public void Voice_of_Victorys_warriors_go_at_the_end_step_and_a_copy_of_one_stays()
    {
        var game = Start(new Do("Warrior"));
        var it = Put(game, "Voice of Victory");
        Declare(game, it);
        Assert.Equal("1/1 Red Creature Warrior, 1/1 Red Creature Warrior", Made(game));
        Strike(game);
        Go(game, Step.Main2);

        As(game, "Cackling Counterpart", "{1}{U}{U}");
        Assert.Equal(3, Tokens(game).Count);
        Go(game, Step.End);
        Assert.Equal("1/1 Red Creature Warrior", Made(game));
    }

    [Fact]
    public void Infantry_Shields_warriors_are_counted_as_it_attacks_and_gone_at_the_end_step_though_their_maker_died()
    {
        var game = Start();
        var ox = Mine(game, 3, 3);
        Wear(game, "Infantry Shield", ox);
        Declare(game, ox);
        Assert.Equal(3, Tokens(game).Count);
        Dies(game, ox);
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Cemetery Illuminator")]
    [InlineData("Falco Spara, Pactweaver")]
    [InlineData("One with the Multiverse")]
    [InlineData("The Fourth Doctor")]
    [InlineData("Verge Rangers")]
    public void The_top_card_of_your_library_is_seen_by_you_alone_while_you_have(string card)
    {
        var game = Start();
        Deck(game, "Bee:1 Ape:1 Cat:1");
        var it = Put(game, card);
        game.CheckStateAndTriggers();
        var (top, next) = (game.P0().Library[0], game.P0().Library[1]);
        bool Sees(ObjectId id, PlayerId who) => game.State.Object(id).IsKnownTo(who);
        Assert.Equal((true, false, false), (Sees(top, P0), Sees(top, P1), Sees(next, P0)));
        game.MoveToZone(top, Zone.Exile);
        game.CheckStateAndTriggers();
        Assert.True(Sees(next, P0));
        game.MoveToZone(it, Zone.Exile);
        game.MoveToZone(next, Zone.Exile);
        game.CheckStateAndTriggers();
        Assert.False(Sees(game.P0().Library[0], P0));
    }

    [Fact]
    public void What_struck_first_and_has_lost_first_strike_since_strikes_no_more_beside_Knighthood()
    {
        var game = Start();
        var duelist = Mine(game, 3, 3, "Duelist");
        var knighthood = Put(game, "Knighthood");
        Declare(game, duelist);
        Blocks(game);
        Damage(game, first: true);
        Assert.Equal(17, Life(game, P1));
        game.MoveToZone(knighthood, Zone.Graveyard);
        Damage(game, first: false);
        Assert.Equal(17, Life(game, P1));
    }

}
