using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 116: a hundred and forty cards whose abilities have a shape no other test shows.</summary>
public sealed class Parcel116Tests : CardPlay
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

    /// <summary>How many cards were looked at by each scry (or surveil) so far.</summary>
    static string Scried(Game game, PlayerId? of = null, bool surveil = false) =>
        string.Join(",", game.Log.OfType<Scryed>().Where(x => x.Surveil == surveil && x.Player == (of ?? P0)).Select(x => x.Top.Count + x.Bottom.Count));

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

    static void Gain(Game game, int life, PlayerId? who = null)
    {
        game.ChangeLife(who ?? P0, life, "test");
        Settle(game);
    }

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

    static ObjectId Come(Game game, CardDefinition card, PlayerId? owner = null)
    {
        var id = Put(game, card, owner ?? P0);
        Settle(game);
        return id;
    }

    static ObjectId Wear(Game game, string attachment, ObjectId on, PlayerId? by = null)
    {
        var id = Put(game, attachment, by, Zone.Hand);
        game.MoveToZone(id, Zone.Battlefield, by ?? P0, attachTo: on);
        Settle(game);
        return id;
    }

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

    static string Counted(Game game, string kind, params ObjectId[] ids) => string.Join(",", ids.Select(x => Counters(game, x, kind)));

    /// <summary>Casts a card in this way for exactly this mana, after seeing that less isn't enough.</summary>
    static ObjectId Way(Game game, string card, string mana, string way, bool settle = true)
    {
        var id = Held(game, card);
        foreach (var less in TooLittle(mana))
            Assert.False(For(game, id, less, way), $"castable for {less}");
        return As(game, id, mana, way, settle: settle);
    }

    /// <summary>A spell that does nothing is cast and, unless told otherwise, resolves with what it triggered.</summary>
    static ObjectId Spell(Game game, string cost, string type = "Instant", PlayerId? by = null, bool settle = true) => As(game, Trick(cost, type), cost, by: by, settle: settle);

    /// <summary>From now on everything that may attack does, and not what the last fight named.</summary>
    static void All(Game game)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (null, null);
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

    /// <summary>"2-1": the cards this player has drawn and discarded so far.</summary>
    static string Flow(Game game, PlayerId? of = null)
    {
        var who = of ?? P0;
        return $"{game.Log.OfType<Drew>().Count(x => x.Player == who && x.Card is not null)}-{game.Log.OfType<Discarded>().Count(x => x.Player == who)}";
    }

    /// <summary>Does this in a main phase of the other player's turn, and goes on in your next.</summary>
    static void Theirs(Game game, Action does)
    {
        Turn(game, P1);
        does();
        Turn(game, P0);
    }

    static ObjectId Junk(Game game, PlayerId? of = null, string name = "Junk") => Held(game, Trick(name: name), of);

    /// <summary>What has triggered waits on the stack while this happens, and then resolves.</summary>
    static void Before(Game game, Action happens)
    {
        game.CheckStateAndTriggers();
        Assert.NotEmpty(game.State.Stack);
        happens();
        Settle(game);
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

    /// <summary>The next turn, with the day or night that the last one's spells make of it.</summary>
    static void Dawn(Game game, PlayerId player)
    {
        var spells = game.State.ThisTurnEventList.OfType<SpellCast>().Count(x => x.Item.Controller == game.State.ActivePlayer);
        Turn(game, player);
        typeof(Game).GetMethod("DayNightAtTurnStart", Hidden).Invoke(game, [spells]);
        Settle(game);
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

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>A player takes a whole turn as the engine plays it, attacking with these (again, in each combat there is). The number of combats.</summary>
    static int Plays(Game game, PlayerId player, ObjectId[] attackers, params (ObjectId Blocker, ObjectId Attacker)[] blocks)
    {
        foreach (var who in new[] { P0, P1 }) (Of(game, who).Rest.Attacking, Of(game, who).Rest.Blocking) = (attackers, blocks);
        game.PlayTurn(player);
        return game.StepsBegunThisTurn(Step.BeginCombat);
    }

    /// <summary>The colored and colorless mana in the pool now, as symbols.</summary>
    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static ObjectId Token(Game game, PlayerId? of = null, string name = "Tok", string cost = "", int power = 1, int toughness = 1) => Put(game, Body(name, power, toughness, "Goblin", cost) with { IsToken = true }, of ?? P0);

    /// <summary>The names of a player's permanents.</summary>
    static string Board(Game game, PlayerId? of = null) => string.Join(",", game.State.Battlefield.Where(x => x.Controller == (of ?? P0)).Select(x => x.Card.Name).Order());

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Exile.Select(x => game.State.Object(x).Card.Name).Order());

    static bool Shuffled(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Any(x => x.Player == (of ?? P0) && x.EffectOf is not null);

    /// <summary>The last defense counter is gone: the siege is defeated.</summary>
    static void Defeat(Game game, ObjectId siege) => Count(game, siege, "defense", -Counters(game, siege, "defense"));

    /// <summary>What is on the stack once all that triggered has been put there.</summary>
    static int Waiting(Game game)
    {
        game.CheckStateAndTriggers();
        return game.State.Stack.Count;
    }

    static string Topmost(Game game, PlayerId? of = null) => game.State.Object(game.State.Player(of ?? P0).Library[0]).Card.Name;

    /// <summary>The names every choice of objects has offered so far, one list a choice.</summary>
    static List<string> Offers(Game game, PlayerId? who = null) => [.. Of(game, who).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(y => Name(game.State, y)).Order()))];

    static CardDefinition Legend(string name, string cost, int power = 2, int toughness = 2, string type = "Bear") => Body(name, power, toughness, type, cost) with { Supertypes = ["Legendary"] };

    [Fact]
    public void Orcish_Mine_loses_ore_each_upkeep_of_yours_and_each_time_the_land_is_tapped_and_then_blows_up()
    {
        var game = Start(new Do("Island"));
        var (land, other) = (Put(game, "Island", P1), Put(game, "Plains", P1));
        var it = Play(game, "Orcish Mine", "{1}{R}{R}");
        Assert.Equal((land, 3), (game.State.Object(it).AttachedTo.Value, Counters(game, it, "ore")));
        Begin(game, Step.Upkeep, P1);
        Tire(game, other);
        Settle(game);
        Assert.Equal(3, Counters(game, it, "ore"));
        Tire(game, land);
        Settle(game);
        Assert.Equal(2, Counters(game, it, "ore"));
        Begin(game, Step.Upkeep);
        Assert.Equal((1, "20:20", Zone.Battlefield), (Counters(game, it, "ore"), Lives(game), In(game, land)));
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "20:18"), (Zones(game, land, it, other), Lives(game)));
    }

    [Fact]
    public void Roc_Hatchling_flies_once_its_last_shell_counter_is_gone()
    {
        var game = Start();
        var it = Play(game, "Roc Hatchling", "{R}");
        Assert.Equal((4, "0/1"), (Counters(game, it, "shell"), Is(game, it)));
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(4, Counters(game, it, "shell"));
        for (var i = 0; i < 3; i++) Begin(game, Step.Upkeep);
        Assert.Equal((1, "0/1"), (Counters(game, it, "shell"), Is(game, it)));
        Begin(game, Step.Upkeep);
        Assert.Equal((0, "3/3 Flying"), (Counters(game, it, "shell"), Is(game, it)));
        Begin(game, Step.Upkeep);
        Assert.Equal("3/3 Flying", Is(game, it));
    }

    [Fact]
    public void Overlord_of_the_Balemurk_cast_for_impending_is_a_creature_after_five_end_steps_of_yours()
    {
        var game = Start(new Do("Hound"));
        Deck(game, "Forest Hound:3 Forest Forest");
        var it = Way(game, "Overlord of the Balemurk", "{1}{B}", "with impending");
        Assert.Equal(("Black Enchantment Avatar Horror", 5, "Hound", 3), (Looks(game, it), Counters(game, it, "time"), HandOf(game), game.P0().Graveyard.Count));
        Turn(game, P1, Step.End);
        Assert.Equal(5, Counters(game, it, "time"));
        for (var i = 0; i < 4; i++) Turn(game, P0, Step.End);
        Assert.Equal((1, false), (Counters(game, it, "time"), Now(game, it).IsCreature));
        Turn(game, P0, Step.End);
        Assert.Equal((0, "5/5 Black Creature Enchantment Avatar Horror"), (Counters(game, it, "time"), Looks(game, it)));
    }

    [Theory]
    [InlineData("Jace Beleren", true, "Jace Beleren")]
    [InlineData("Ava", true, "")]
    [InlineData("Jace Beleren", false, "")]
    public void Overlord_of_the_Balemurk_for_its_mana_cost_has_no_time_counters_and_mills_when_it_attacks(string wants, bool yes, string hand)
    {
        var game = Start(new Do(wants, yes: yes, few: !yes));
        var it = Play(game, "Overlord of the Balemurk", "{3}{B}{B}");
        Assert.Equal((0, "5/5", 4), (Counters(game, it, "time"), PT(game, it), game.P0().Graveyard.Count));
        Deck(game, "Forest Forest Forest");
        Top(game, wants == "Ava" ? Body("Ava", type: "Avatar") : Named("Jace Beleren"));
        Assert.Equal("Overlord of the Balemurk", Declare(game, it));
        Assert.Equal((hand, hand == "" ? 8 : 7), (HandOf(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("nonlegendary", "no", "Battlefield,Graveyard,Graveyard")]
    [InlineData("all legendary", "no", "Graveyard,Battlefield,Battlefield")]
    [InlineData("all legendary", "yes", "Graveyard,Graveyard,Graveyard")]
    public void Invasion_of_Fiora_destroys_legendary_or_other_creatures_or_both(string mode, string both, string zones)
    {
        var game = Start();
        var lord = Put(game, Body("Lord") with { Supertypes = ["Legendary"] }, P1);
        var (foe, mine) = (Foe(game), Mine(game));
        Say(game, "Choose a mode", mode);
        Say(game, "another mode", both);
        var it = Play(game, "Invasion of Fiora // Marchesa, Resolute Monarch", "{4}{B}{B}");
        Assert.Equal((zones, 4), (Zones(game, lord, foe, mine), Counters(game, it, "defense")));
    }

    [Theory]
    [InlineData("Foe", "0,0,1")]
    [InlineData("none", "2,1,1")]
    public void Marchesa_Resolute_Monarch_strips_one_permanent_of_every_counter_as_she_attacks(string wants, string left)
    {
        var game = Start();
        var siege = Put(game, "Invasion of Fiora // Marchesa, Resolute Monarch");
        Say(game, "mode", "nonlegendary");
        Settle(game);
        Defeat(game, siege);
        var it = game.State.Battlefield.Single(x => x.Card.Name.StartsWith("Marchesa")).Id;
        Assert.Equal(("3/6 Deathtouch,Menace", "3/6 Black Creature Human Noble"), (Is(game, it), Looks(game, it)));
        var (foe, mine) = (Foe(game), Mine(game));
        Count(game, foe, "+1/+1", 2);
        Count(game, foe, "flying", 1);
        Count(game, mine, "+1/+1", 1);
        game.Emit(new SummoningSicknessCleared(P0));
        Say(game, "", wants);
        Declare(game, it);
        Assert.Equal(left, $"{Counters(game, foe)},{Counters(game, foe, "flying")},{Counters(game, mine)}");
        Assert.Equal("Foe,Marchesa, Resolute Monarch,Mine", Offer(game));
    }

    [Theory]
    [InlineData(0, true, "1-0", 19)]
    [InlineData(1, true, "0-0", 17)]
    [InlineData(1, false, "1-0", 16)]
    [InlineData(2, true, "1-0", 17)]
    public void Marchesa_Resolute_Monarch_draws_unless_you_were_dealt_combat_damage_since_your_last_turn(int when, bool combat, string flow, int life)
    {
        var game = Start();
        var siege = Put(game, "Invasion of Fiora // Marchesa, Resolute Monarch");
        Say(game, "mode", "nonlegendary");
        Settle(game);
        Defeat(game, siege);
        var foe = Foe(game, 3);
        if (when == 2) Hit(game, foe, P0, 2);
        Turn(game, P1);
        if (when == 1) Hit(game, foe, P0, 3, combat);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((flow, life), (Flow(game), Life(game)));
    }

    [Fact]
    public void Corrosion_rusts_the_artifacts_of_an_opponent_destroys_what_is_rusted_through_and_takes_all_rust_along()
    {
        var game = Start();
        var it = Play(game, "Corrosion", "{1}{B}{R}");
        for (var i = 0; i < 3; i++) Put(game, "Swamp");
        var (one, three, mine, free) = (Put(game, Thing("One", "{1}", "Artifact"), P1), Put(game, Thing("Three", "{3}", "Artifact"), P1), Put(game, Thing("Mine", "{2}", "Artifact"), P0), Put(game, Thing("Free", "", "Artifact"), P0));
        Say(game, "", "One", P1);
        Use(game, Put(game, "Welding Jar", P1), "regenerate", P1);
        Go(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield,Battlefield,Graveyard", 1, 0, 1), (Zones(game, one, three, mine, free), Counters(game, three, "rust"), Counters(game, mine, "rust"), Counters(game, it, "age")));
        Count(game, mine, "rust", 1);
        Count(game, mine, "charge", 1);
        var bear = Foe(game);
        Count(game, bear, "rust", 1);
        Dies(game, it);
        Assert.Equal((0, 0, 0, 1), (Counters(game, three, "rust"), Counters(game, mine, "rust"), Counters(game, bear, "rust"), Counters(game, mine, "charge")));
    }

    [Fact]
    public void Corrosion_goes_when_its_upkeep_is_not_paid()
    {
        var game = Start();
        var it = Enter(game, "Corrosion");
        Put(game, "Swamp");
        Go(game, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Go(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Ria_Ivor_turns_the_combat_damage_of_one_creature_to_a_player_into_Mites()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Ria Ivor, Bane of Bladehold", "{2}{W}{B}");
        var (mine, other) = (Mine(game), Mine(game, 1, 1, "Other"));
        Foe(game);
        Assert.Equal("Mine,Other,Ria Ivor, Bane of Bladehold", Declare(game, it, mine, other) is var all ? string.Join(",", all.Replace("Ria Ivor, Bane", "Ria Ivor; Bane").Split(',').Order()).Replace(";", ",") : null);
        Assert.Equal(("3/4", "3/2", "2/1"), (PT(game, it), PT(game, mine), PT(game, other)));
        Assert.Contains("Foe", Offer(game));
        Strike(game);
        Assert.Equal((15, 3), (Life(game, P1), Tokens(game).Count));
        var mite = Tokens(game)[0].Id;
        Assert.Equal("1/1 Colorless Artifact Creature Mite Phyrexian", Looks(game, mite));
        Turn(game, P0);
        Fight(game, [mite]);
        Assert.Equal((14, 1), (Life(game, P1), game.P1().Poison));
        Turn(game, P1);
        var foe = Foe(game, name: "Late");
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (mite, foe)));
    }

    [Fact]
    public void Ria_Ivor_leaves_damage_to_a_creature_and_the_combats_after_it_alone()
    {
        var game = Start(new Do("Mine"));
        Enter(game, "Ria Ivor, Bane of Bladehold");
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        Declare(game, mine);
        Blocks(game, (foe, mine));
        Strike(game);
        Assert.Equal((2, 0, 20), (Damage(game, foe), Tokens(game).Count, Life(game, P1)));
        Turn(game, P1, Step.BeginCombat);
        game.Emit(new CombatEnded());
        Hit(game, mine, P1, 2);
        Assert.Equal((18, 0), (Life(game, P1), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Horror", 2)]
    [InlineData("Nightmare", 2)]
    [InlineData("Bear", 0)]
    public void Umbris_exiles_down_to_a_land_for_itself_and_each_Nightmare_or_Horror_of_yours_and_grows(string type, int more)
    {
        var game = Start();
        Deck(game, "Ox:3 Rune:1:Instant Forest Cat:2 Plains Hound:2", P1);
        Exiled(game, Trick(name: "Mine"), P0);
        var it = Play(game, "Umbris, Fear Manifest", "{3}{U}{B}");
        Assert.Equal(("Forest,Ox,Rune", "4/4"), (ExileOf(game, P1), PT(game, it)));
        Come(game, Body("Theirs", type: "Horror"), P1);
        Assert.Equal("4/4", PT(game, it));
        Come(game, Body("New", type: type));
        Assert.Equal((3 + more, $"{4 + more}/{4 + more}"), (game.P1().Exile.Count, PT(game, it)));
    }

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId owner) => Put(game, card, owner, Zone.Exile);

    [Fact]
    public void Lotus_Field_enters_tapped_costs_two_lands_and_taps_for_three_of_a_color()
    {
        var game = Start(new Do("Island|Swamp"));
        var lands = new[] { "Island", "Swamp", "Plains" }.Select(x => Put(game, x)).ToArray();
        Put(game, "Mountain", P1);
        var it = PlayLand(game, "Lotus Field");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Battlefield", true, true, "Mountain"), (Zones(game, [.. lands, it]), Tapped(game, it), Has(game, it, "Hexproof"), Board(game, P1)));
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Pool(game, "");
        game.TapsForManaByHand = [P0];
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TapForMana>().Single(x => x.Source == it && x.Color == Color.Blue), P0);
        game.TapsForManaByHand = [];
        Assert.Equal("UUU", Pooled(game));
    }

    [Fact]
    public void Lotus_Field_with_one_other_land_goes_with_it()
    {
        var game = Start();
        var land = Put(game, "Island");
        var it = PlayLand(game, "Lotus Field");
        Assert.Equal("Graveyard,Graveyard", Zones(game, land, it));
    }

    [Fact]
    public void Portal_to_Phyrexia_costs_three_creatures_of_the_opponents_choice_and_takes_the_dead()
    {
        var game = Start(new Do("Dead"), new Do("A|B|D"));
        var theirs = new[] { "A", "B", "C", "D" }.Select(x => Foe(game, name: x)).ToArray();
        var mine = Mine(game);
        var it = Play(game, "Portal to Phyrexia", "{9}");
        Assert.Equal(("Graveyard,Graveyard,Battlefield,Graveyard", Zone.Battlefield), (Zones(game, theirs), In(game, mine)));
        var dead = Grave(game, Body("Dead", 3, 3, "Hound"), P1);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Begin(game, Step.Upkeep);
        Assert.Equal((P0, "3/3 Green Creature Hound Phyrexian"), (Whose(game, dead), Looks(game, dead)));
        Assert.Equal("A,B,D,Dead", Offer(game));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Lord_Xander_takes_half_of_hand_library_and_permanents_rounded_down()
    {
        var game = Start(null, new Do("J1|J2|A|B|Plains"));
        foreach (var i in Enumerable.Range(1, 5)) Junk(game, P1, "J" + i);
        Junk(game);
        var it = Play(game, "Lord Xander, the Collector", "{4}{U}{B}{R}");
        Assert.Equal(("6/6", "J3,J4,J5", 1), (PT(game, it), HandOf(game, P1), Hand(game)));
        Top(game, "Plains", P1);
        Declare(game, it);
        Assert.Equal((21, 40), (Library(game, P1), Library(game)));
        foreach (var name in new[] { "A", "B", "C" }) Foe(game, name: name);
        Stone(game, P1);
        Charm(game, P1);
        Put(game, "Plains", P1);
        Mine(game);
        Dies(game, it);
        Assert.Equal(("C,Charm,Plains,Stone", "Mine"), (Board(game, P1), Board(game)));
    }

    [Fact]
    public void Emrakul_the_World_Anew_takes_all_creatures_as_it_is_cast_and_all_of_yours_go_when_it_leaves()
    {
        var game = Start(new Do("P1"));
        var (foe, second, stone, mine) = (Foe(game), Foe(game, name: "Second"), Stone(game, P1), Mine(game));
        var it = Play(game, "Emrakul, the World Anew", "{12}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((Zone.Stack, P0, P0, P1), (In(game, it), Whose(game, foe), Whose(game, second), Whose(game, stone)));
        Settle(game);
        Assert.Equal("12/12 Flying", Is(game, it).Split(',')[0]);
        Turn(game, P1);
        Assert.Equal(P0, Whose(game, foe));
        var late = Foe(game, name: "Late");
        Dies(game, it);
        Assert.Equal("Graveyard,Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, foe, second, mine, late, stone));
    }

    [Theory]
    [InlineData("Murder", "{1}{B}{B}", false)]
    [InlineData("Prodigal Sorcerer", "{2}{U}", false)]
    [InlineData("old Prodigal Sorcerer", "", true)]
    public void Emrakul_the_World_Anew_is_protected_from_spells_and_from_what_was_cast_this_turn(string from, string mana, bool may)
    {
        var game = Start(null, new Do("Emrakul, the World Anew"));
        var it = Put(game, "Emrakul, the World Anew");
        var other = Mine(game);
        Turn(game, P1);
        if (from == "Murder")
            As(game, from, mana, by: P1);
        else
        {
            var pinger = mana == "" ? Put(game, "Prodigal Sorcerer", P1) : As(game, from, mana, by: P1);
            game.Emit(new SummoningSicknessCleared(P1));
            Use(game, pinger, by: P1);
        }
        Assert.Equal(may, Offer(game, who: P1).Contains("Emrakul"));
        Assert.Equal((Zone.Battlefield, may ? 1 : 0), (In(game, it), Damage(game, it)));
        Assert.Equal(may, In(game, other) == Zone.Battlefield && Damage(game, other) == 0);
    }

    [Theory]
    [InlineData("{C}{C}{C}{C}{C}{C}", Zone.Battlefield)]
    [InlineData("{C}{C}{C}{C}{C}{W}", Zone.Graveyard)]
    public void Emrakul_the_World_Anew_is_cast_for_six_colorless_when_discarded(string mana, Zone zone)
    {
        var game = Start(new Do("P1"));
        var foe = Foe(game);
        var it = Held(game, "Emrakul, the World Anew");
        Pool(game, mana);
        game.Discard(P0, it);
        Settle(game);
        Assert.Equal((zone, zone == Zone.Battlefield ? P0 : P1), (In(game, it), Whose(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Alpine_Guide_fetches_a_Mountain_must_attack_and_takes_a_Mountain_along(bool yes)
    {
        var game = Start(new Do(yes: yes));
        Deck(game, "Island Mountain");
        var theirs = Put(game, "Mountain", P1);
        var it = Play(game, "Alpine Guide", "{2}{R}");
        Assert.Equal(("3/3", yes ? 1 : 0, yes), (PT(game, it), On(game, "Mountain"), Shuffled(game)));
        if (yes) Assert.True(game.State.Battlefield.Single(x => x.Card.Name == "Mountain" && x.Controller == P0).Tapped);
        Put(game, "Island");
        Put(game, "Mountain");
        Assert.Equal("Alpine Guide", Declare(game));
        game.Emit(new CombatEnded());
        game.MoveToZone(it, Zone.Hand);
        Settle(game);
        Assert.Equal((yes ? 1 : 0, 1, Zone.Battlefield), (On(game, "Mountain"), On(game, "Island"), In(game, theirs)));
    }

    [Fact]
    public void Foggy_Swamp_Visions_copies_creature_cards_of_any_graveyard_until_your_end_step_for_waterbent_mana()
    {
        var game = Start(new Do("Hound|Cat|Helper", number: 2));
        var (helper, stone) = (Mine(game, name: "Helper"), Stone(game));
        ObjectId[] dead = [Grave(game, Body("Hound", 4, 3, "Hound")), Grave(game, Body("Cat", 1, 2, "Cat"), P1), Grave(game, Body("Rat"))];
        Grave(game, Trick());
        var it = As(game, "Foggy Swamp Visions", "{1}{B}{B}");
        Assert.Equal(("TT", "Exile,Exile,Graveyard", "1/2 Green Creature Cat, 4/3 Green Creature Hound"), (Turned(game, helper, stone), Zones(game, dead), Made(game)));
        var other = Token(game);
        Turn(game, P1, Step.End);
        Assert.Equal(3, Tokens(game).Count);
        Turn(game, P0, Step.End);
        Assert.Equal(other, Tokens(game).Single().Id);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Foggy_Swamp_Visions_cast_without_helpers_has_no_targets_and_its_tokens_go_this_turn()
    {
        var game = Start(new Do("Hound", number: 1));
        var dead = Grave(game, Body("Hound", 4, 3, "Hound"));
        As(game, "Foggy Swamp Visions", "{1}{B}{B}");
        Assert.Equal((Zone.Graveyard, 0), (In(game, dead), Tokens(game).Count));
        As(game, "Foggy Swamp Visions", "{2}{B}{B}");
        Assert.Equal((Zone.Exile, 1), (In(game, dead), Tokens(game).Count));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true, "Graveyard", 5)]
    [InlineData(false, "Battlefield", 0)]
    public void The_Serpent_Society_is_warded_by_five_poison_counters(bool yes, string zone, int poison)
    {
        var game = Start(null, new Do("The Serpent Society", yes: yes));
        var it = Play(game, "The Serpent Society", "{1}{B}{G}");
        Assert.Equal("3/4 Deathtouch", Is(game, it));
        Cast(game, "Murder", P1);
        Assert.Equal((zone, poison), (Zones(game, it), game.P1().Poison));
    }

    [Theory]
    [InlineData("Deathtouch", false, "Graveyard,Battlefield")]
    [InlineData("Flying", false, "Battlefield,Battlefield")]
    [InlineData("Deathtouch", true, "Battlefield,Battlefield")]
    public void The_Serpent_Society_avenges_another_creature_of_yours_with_deathtouch(string keyword, bool theirs, string zones)
    {
        var game = Start(null, new Do("Tok|Foe"));
        Enter(game, "The Serpent Society");
        var (foe, other, token) = (Foe(game), Foe(game, name: "Other"), Token(game, P1));
        var dying = Put(game, Body("Dying", keywords: keyword), theirs ? P1 : P0);
        Dies(game, dying);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, foe, other), In(game, token)));
    }

    [Fact]
    public void The_Serpent_Society_does_not_avenge_itself()
    {
        var game = Start();
        var it = Enter(game, "The Serpent Society");
        var foe = Foe(game);
        Dies(game, it);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Foe", "Battlefield,Graveyard,Battlefield")]
    [InlineData("Jace Beleren", "Battlefield,Battlefield,Graveyard")]
    public void Sheoldred_costs_a_nontoken_creature_or_planeswalker_of_the_opponents_choice(string wants, string zones)
    {
        var game = Start(null, new Do("Tok|Stone|" + wants));
        var (token, foe, jace, stone, mine) = (Token(game, P1), Foe(game), Put(game, "Jace Beleren", P1), Stone(game, P1), Mine(game));
        var it = Play(game, "Sheoldred // The True Scriptures", "{3}{B}{B}");
        Assert.Equal((zones, "Battlefield,Battlefield", "4/5 Menace"), (Zones(game, token, foe, jace), Zones(game, stone, mine), Is(game, it)));
    }

    [Fact]
    public void Sheoldred_becomes_The_True_Scriptures_once_an_opponent_has_eight_cards_in_the_graveyard_and_comes_back()
    {
        var game = Start(new Do("Foe|Jace Beleren"));
        var it = Put(game, "Sheoldred // The True Scriptures");
        Settle(game);
        for (var i = 0; i < 9; i++) Grave(game, Trick());
        for (var i = 0; i < 7; i++) Grave(game, Trick(), P1);
        Assert.False(Offered(game, it, "{4}{B}"));
        Grave(game, Trick(), P1);
        var (foe, other, mine) = (Foe(game), Foe(game, name: "Other"), Mine(game));
        OnlyAsASorcery(game, it, "{4}{B}");
        Pay(game, it, "{4}{B}");
        Assert.Equal(("Black Enchantment Saga", "Graveyard,Battlefield,Battlefield", 1), (Looks(game, it), Zones(game, foe, other, mine), Counters(game, it, "lore")));
        for (var i = 0; i < 4; i++) Junk(game, P1);
        Junk(game);
        Turn(game, P0, Step.Main1);
        Assert.Equal((1, 37, 15, 1), (Hand(game, P1), Library(game, P1), game.P1().Graveyard.Count, Hand(game)));
        var dead = Grave(game, Body("Dead"));
        Turn(game, P0, Step.Main1);
        // It entered anew, and the opponent had to give up the other one.
        Assert.Equal((P0, P0, "4/5 Black Creature Phyrexian Praetor", Zone.Graveyard, 0), (Whose(game, foe), Whose(game, dead), Looks(game, it), In(game, other), Counters(game, it, "lore")));
    }

    [Fact]
    public void Custodi_Lich_costs_a_creature_when_you_become_the_monarch_and_not_while_you_are()
    {
        var game = Start(new Do("P1"), new Do("B"));
        var (a, b) = (Foe(game, name: "A"), Foe(game, name: "B"));
        var it = Play(game, "Custodi Lich", "{3}{B}{B}");
        Assert.Equal((P0, "Battlefield,Graveyard", "4/2"), (game.State.Monarch, Zones(game, a, b), PT(game, it)));
        Cast(game, "Custodi Lich");
        Assert.Equal(Zone.Battlefield, In(game, a));
        Turn(game, P1);
        Fight(game, [a]);
        Assert.Equal((P1, Zone.Battlefield), (game.State.Monarch, In(game, a)));
    }

    [Fact]
    public void Phyrexian_Devourer_eats_your_library_and_dies_of_a_power_of_seven()
    {
        var game = Start();
        var it = Play(game, "Phyrexian Devourer", "{6}");
        Deck(game, "Ox:3 Forest Cat:2 Hound:4");
        Pay(game, it);
        Assert.Equal(("4/4", "Ox"), (PT(game, it), ExileOf(game)));
        Pay(game, it);
        Pay(game, it);
        Assert.Equal(("6/6", Zone.Battlefield), (PT(game, it), In(game, it)));
        Count(game, it, "+1/+1", -2);
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, "Cat,Forest,Hound,Ox"), (In(game, it), ExileOf(game)));
    }

    [Fact]
    public void Jihad_strengthens_all_white_creatures_while_the_opponent_has_a_nontoken_of_the_color()
    {
        var game = Start(new Do(says: "Black"));
        var (mine, theirs, green) = (Mine(game, cost: "{W}"), Foe(game, cost: "{W}"), Mine(game, name: "Green"));
        var (black, second, token) = (Foe(game, name: "Black", cost: "{B}"), Charm(game, P1, cost: "{B}"), Token(game, P1, cost: "{B}"));
        var own = Mine(game, name: "Own", cost: "{B}");
        var it = Play(game, "Jihad", "{W}{W}{W}");
        Assert.Equal(("4/3", "4/3", "2/2", "2/2"), (PT(game, mine), PT(game, theirs), PT(game, green), PT(game, black)));
        Dies(game, black);
        Assert.Equal(("4/3", Zone.Battlefield), (PT(game, mine), In(game, it)));
        Dies(game, second);
        Assert.Equal(("2/2", Zone.Graveyard, "Battlefield,Battlefield"), (PT(game, mine), In(game, it), Zones(game, token, own)));
    }

    [Fact]
    public void Jihad_naming_a_color_the_opponent_lacks_does_nothing_and_goes()
    {
        var game = Start(new Do(says: "Red"));
        var mine = Mine(game, cost: "{W}");
        Token(game, P1, cost: "{R}");
        var it = Cast(game, "Jihad", settle: false);
        ResolveTop(game);
        Assert.Equal((Zone.Battlefield, "2/2"), (In(game, it), PT(game, mine)));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("tie")]
    [InlineData("fewer")]
    [InlineData("tokens")]
    public void Call_to_Arms_lasts_while_the_chosen_color_is_the_most_common(string change)
    {
        var game = Start(new Do(says: "Red"));
        var (mine, theirs, other) = (Mine(game, cost: "{W}"), Foe(game, cost: "{W}"), Mine(game, name: "Green"));
        var red = Foe(game, name: "Red", cost: "{R}");
        Charm(game, P1, cost: "{R}");
        var it = Play(game, "Call to Arms", "{1}{W}");
        Assert.Equal(("3/3", "3/3", "2/2", "2/2"), (PT(game, mine), PT(game, theirs), PT(game, other), PT(game, red)));
        if (change == "fewer") Dies(game, red);
        else for (var i = 0; i < (change == "tie" ? 1 : 3); i++)
            Put(game, Body("Blue", cost: "{W}") with { IsToken = change == "tokens" }, P1);
        Settle(game);
        Assert.Equal(change == "tokens" ? ("3/3", Zone.Battlefield) : ("2/2", Zone.Graveyard), (PT(game, mine), In(game, it)));
    }

    [Theory]
    [InlineData("Hound", "Cat", true, Zone.Battlefield)]
    [InlineData("Hound", "Hound", true, Zone.Library)]
    [InlineData("Hound", "Cat", false, Zone.Library)]
    [InlineData("Rune", "Cat", true, Zone.Library)]
    public void Sphinx_Ambassador_takes_a_creature_whose_name_the_opponent_does_not_guess(string search, string named, bool yes, Zone zone)
    {
        var game = Start(new Do(search), new Do(says: named));
        Deck(game, "Cat:2 Hound:3 Rune:1:Instant", P1);
        var card = game.Find(search).Id;
        var it = Play(game, "Sphinx Ambassador", "{5}{U}{U}");
        Assert.Equal("5/5 Flying", Is(game, it));
        if (!yes) Say(game, "onto the battlefield", "no");
        Fight(game, [it]);
        Assert.Equal((zone, 15, true, 43 - (zone == Zone.Battlefield ? 1 : 0)), (In(game, card), Life(game, P1), Shuffled(game, P1), Library(game, P1)));
        if (zone == Zone.Battlefield) Assert.Equal(P0, Whose(game, card));
        Assert.Single(Of(game, P1).Asked.OfType<ChooseOne>());
    }

    [Fact]
    public void Cool_but_Rude_loots_burns_and_searches()
    {
        var game = Start(new Do("Junk|Prize"));
        var it = Play(game, "Cool but Rude", "{1}{R}");
        var (mine, second) = (Mine(game), Mine(game, name: "Second"));
        Fight(game, [mine, second]);
        Assert.Equal("0-0", Flow(game));
        Junk(game);
        Turn(game, P0, Step.Untap, Step.Main1);
        Fight(game, [mine, second]);
        Assert.Equal(("1-1", "20:12"), (Flow(game), Lives(game)));
        Assert.False(Offered(game, it, "{1}{R}", "level 3"));
        OnlyAsASorcery(game, it, "{1}{R}", "level 2");
        Pay(game, it, "{1}{R}", "level 2");
        Junk(game);
        Turn(game, P0, Step.Untap, Step.Main1);
        Fight(game, [mine]);
        Assert.Equal(("2-2", "20:8"), (Flow(game), Lives(game)));
        foreach (var id in game.P0().Hand.ToList()) game.MoveToZone(id, Zone.Exile);
        Top(game, Trick(name: "Prize"));
        Junk(game, P1);
        Begin(game, Step.Main2);
        Pay(game, it, "{1}{R}", "level 3");
        Assert.Equal(("2-3", "20:6", 0, true), (Flow(game), Lives(game), Hand(game), Shuffled(game)));
        Assert.Contains("Prize", GraveOf(game));
        Turn(game, P1);
        game.Discard(P1, game.P1().Hand[0]);
        Settle(game);
        Assert.Equal("20:6", Lives(game));
    }

    [Fact]
    public void Cool_but_Rude_need_not_discard()
    {
        var game = Start(new Do(no: "discard"));
        Enter(game, "Cool but Rude");
        Junk(game);
        Fight(game, [Mine(game)]);
        Assert.Equal("0-0", Flow(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Flagstones_of_Trokair_is_replaced_by_a_Plains_card_when_it_dies(bool yes)
    {
        var game = Start(new Do("Temple Garden|Keep", yes: yes, no: "pay"));
        Deck(game, "Island Temple Garden".Replace("Temple Garden", "Plains"));
        var garden = Top(game, "Temple Garden");
        var it = PlayLand(game, "Flagstones of Trokair");
        Assert.Equal("W", TapsFor(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, yes ? Zone.Battlefield : Zone.Library, yes), (In(game, it), In(game, garden), Shuffled(game)));
        if (yes) Assert.Equal((true, "Plains,Temple Garden"), (Tapped(game, garden), Offer(game, "search")));
    }

    [Fact]
    public void Flagstones_of_Trokair_leaving_otherwise_finds_nothing()
    {
        var game = Start();
        Top(game, "Plains");
        var it = Put(game, "Flagstones of Trokair");
        game.MoveToZone(it, Zone.Exile);
        Settle(game);
        Assert.Equal(0, On(game, "Plains"));
    }

    [Fact]
    public void Vizier_of_the_Anointed_buries_a_card_with_embalm_or_eternalize_and_draws_for_its_use()
    {
        var game = Start(new Do("Sacred Cat"));
        Deck(game, "Ox:3");
        var cat = Top(game, "Sacred Cat");
        Top(game, "Fanatic of Rhonas");
        var it = Play(game, "Vizier of the Anointed", "{3}{U}");
        Assert.Equal(("2/4", Zone.Graveyard, "Fanatic of Rhonas,Sacred Cat", true), (PT(game, it), In(game, cat), Offer(game, "search"), Shuffled(game)));
        Pay(game, cat, "{W}", "embalm", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("1-0", 0), (Flow(game), Tokens(game).Count));
        Settle(game);
        Assert.Equal(("1-0", 1), (Flow(game), Tokens(game).Count));
        var theirs = Grave(game, "Sacred Cat", P1);
        Turn(game, P1);
        Use(game, theirs, "embalm", P1);
        Assert.Equal("1-0", Flow(game));
        Assert.Single(Tokens(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Relic_Seeker_searches_for_an_equipment_as_it_becomes_renowned(bool yes)
    {
        var game = Start(new Do("Bonesplitter", yes: yes));
        Deck(game, "Stone:1:Artifact Bonesplitter".Replace(" Bonesplitter", ""));
        var found = Top(game, "Bonesplitter");
        var it = Play(game, "Relic Seeker", "{1}{W}");
        Hit(game, it, P1, 2, false);
        Assert.Equal("2/2", PT(game, it));
        Fight(game, [it]);
        Assert.Equal(("3/3", yes ? Zone.Hand : Zone.Library, yes), (PT(game, it), In(game, found), Shuffled(game)));
        if (yes) Assert.Equal("Bonesplitter", Offer(game, "search"));
        Top(game, "Leonin Scimitar");
        Turn(game, P0);
        Fight(game, [it]);
        Assert.Equal(("3/3", yes ? 1 : 0), (PT(game, it), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Infectious_Bloodlust_drives_a_creature_and_spreads_when_it_dies(bool yes)
    {
        var game = Start(new Do("Infectious Bloodlust|Mine", yes: yes));
        var found = Top(game, "Infectious Bloodlust");
        var mine = Mine(game);
        Tire(game, mine);
        var it = Play(game, "Infectious Bloodlust", "{1}{R}");
        Assert.Equal("4/3 Haste", Is(game, mine));
        game.Emit(new Untapped(mine));
        Assert.Equal("Mine", Declare(game));
        Dies(game, mine);
        Assert.Equal((Zone.Graveyard, yes ? Zone.Hand : Zone.Library), (In(game, it), In(game, found)));
    }

    [Fact]
    public void Infectious_Bloodlust_leaving_first_finds_nothing()
    {
        var game = Start();
        Top(game, "Infectious Bloodlust");
        var mine = Mine(game);
        var it = Wear(game, "Infectious Bloodlust", mine);
        Dies(game, it);
        Dies(game, mine);
        Assert.Equal(0, Hand(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Krosan_Tusker_finds_a_basic_land_before_the_card_is_drawn(bool yes)
    {
        var game = Start(new Do("Island", yes: yes));
        Top(game, "Temple Garden");
        Top(game, "Island");
        Assert.Equal("6/5", PT(game, Play(game, "Krosan Tusker", "{5}{G}{G}")));
        var it = Held(game, "Krosan Tusker");
        Pay(game, it, "{2}{G}", "cycling", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((yes ? "Island" : "", "0-1", Zone.Graveyard), (HandOf(game), Flow(game), In(game, it)));
        if (yes) Assert.DoesNotContain("Temple Garden", Offer(game, "search"));
        Settle(game);
        Assert.Equal("1-1", Flow(game));
    }

    [Theory]
    [InlineData("{B}")]
    [InlineData("{R}")]
    public void Asmoranomardicadaistinaculdacar_is_cast_after_a_discard_and_finds_its_cookbook(string mana)
    {
        var game = Start(new Do("The Underworld Cookbook"));
        Deck(game, "Ox:3");
        var book = Top(game, "The Underworld Cookbook");
        var it = Held(game, "Asmoranomardicadaistinaculdacar");
        Assert.False(For(game, it, "{W}{U}{B}{R}{G}{5}"));
        game.Discard(P1, Junk(game, P1));
        Assert.False(For(game, it, mana));
        game.Discard(P0, Junk(game));
        Assert.False(For(game, it, "{G}"));
        As(game, it, mana);
        Assert.Equal(("3/3", Zone.Hand, "The Underworld Cookbook", true), (PT(game, it), In(game, book), Offer(game, "search"), Shuffled(game)));
    }

    [Fact]
    public void Asmoranomardicadaistinaculdacar_feeds_two_foods_to_a_creature_that_hurts_itself()
    {
        var game = Start(new Do("Food|Foe"));
        var it = Enter(game, "Asmoranomardicadaistinaculdacar");
        ObjectId Food() => Put(game, Thing("Food", "{1}", "Artifact") with { Subtypes = ["Food"] }, P0);
        var (foe, one) = (Foe(game, 2, 7, keywords: "Lifelink"), Food());
        Stone(game);
        Assert.False(Offered(game, it));
        var (two, three) = (Food(), Food());
        Pay(game, it);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", 6, "20:26"), (Zones(game, one, two, three), Damage(game, foe), Lives(game)));
    }

    [Fact]
    public void Sakiko_makes_lasting_mana_of_the_combat_damage_your_creatures_deal_to_players()
    {
        var game = Start();
        Play(game, "Sakiko, Mother of Summer", "{4}{G}{G}");
        var (mine, blocked, foe) = (Mine(game, 3), Mine(game, name: "Blocked"), Foe(game));
        Pool(game, "{R}");
        Fight(game, [mine, blocked], (foe, blocked));
        Assert.Equal(("GGG", "20:17"), (Pooled(game), Lives(game)));
        Go(game, Step.Main2);
        Go(game, Step.End);
        Assert.Equal("GGG", Pooled(game));
        Turn(game, P1);
        Assert.Equal("", Pooled(game));
        Hit(game, foe, P0, 2);
        Hit(game, mine, P1, 2, false);
        Assert.Equal(("", ""), (Pooled(game), Pooled(game, P1)));
    }

    [Fact]
    public void Urabrask_burns_for_each_instant_or_sorcery_and_turns_after_three()
    {
        var game = Start();
        var it = Play(game, "Urabrask // The Great Work", "{2}{R}{R}");
        Assert.Equal("4/4 FirstStrike", Is(game, it));
        Spell(game, "{1}");
        Assert.Equal(("20:19", "R"), (Lives(game), Pooled(game)));
        Spell(game, "{2}", "Artifact");
        Spell(game, "{1}", by: P1);
        Assert.Equal("20:19", Lives(game));
        Spell(game, "{1}", "Sorcery");
        Assert.False(Offered(game, it, "{R}"));
        Spell(game, "{1}");
        Assert.Equal(("20:17", "R"), (Lives(game), Pooled(game)));
        OnlyAsASorcery(game, it, "{R}");
        var (foe, big, mine) = (Foe(game), Foe(game, 2, 5, "Big"), Mine(game));
        Pay(game, it, "{R}");
        Assert.Equal(("20:14", "Graveyard,Battlefield,Battlefield", 3, "Red Enchantment Saga"), (Lives(game), Zones(game, foe, big, mine), Damage(game, big), Looks(game, it)));
        Turn(game, P0, Step.Main1);
        Assert.Equal(3, On(game, "Treasure Token") + On(game, "Treasure"));
        var (theirs, old) = (Grave(game, "Divination", P1), Grave(game, "Shock"));
        Say(game, "", "P1");
        Turn(game, P0, Step.Main1);
        Assert.Equal(("4/4 Red Creature Phyrexian Praetor", 0), (Looks(game, it), Counters(game, it, "lore")));
        As(game, theirs, "{2}{U}");
        As(game, old, "{R}");
        Assert.Equal(("Exile,Exile", 2, "20:10"), (Zones(game, theirs, old), Hand(game), Lives(game)));
        Turn(game, P0);
        Assert.False(For(game, Grave(game, "Shock"), "{R}"));
    }

    [Fact]
    public void Brazen_Collector_makes_red_mana_that_lasts_as_it_attacks()
    {
        var game = Start();
        var it = Play(game, "Brazen Collector", "{1}{R}");
        Pool(game, "{G}");
        Declare(game, it);
        Assert.Equal(("2/1 FirstStrike", "R"), (Is(game, it), Pooled(game)));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal("R", Pooled(game));
        Turn(game, P1);
        Assert.Equal("", Pooled(game));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Alluring_Suitor_becomes_a_Deadly_Dancer_with_mana_when_just_two_attack(int count, bool turns)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Alluring Suitor // Deadly Dancer", "{2}{R}");
        Assert.Equal("2/3 Red Creature Vampire", Looks(game, it));
        var others = Enumerable.Range(0, 3).Select(i => Mine(game, name: "Mine" + i)).ToArray();
        Declare(game, others[..count]);
        Assert.Equal((turns ? "3/3 Trample" : "2/3", turns ? "RR" : ""), (Is(game, it), Pooled(game)));
        Strike(game);
        Go(game, Step.Main2);
        Assert.Equal(turns ? "RR" : "", Pooled(game));
        if (!turns) return;
        Foe(game);
        Say(game, "", "Mine1");
        Pay(game, it, "{R}{R}");
        Assert.Equal(("4/3", "3/2", "2/2"), (PT(game, it), PT(game, others[1]), PT(game, others[0])));
        Assert.Equal("Foe,Mine0,Mine1,Mine2", Offer(game));
        Turn(game, P1);
        Assert.Equal(("3/3", "2/2", ""), (PT(game, it), PT(game, others[1]), Pooled(game)));
    }

    [Fact]
    public void Sakura_Tribe_Springcaller_gives_a_green_mana_in_your_upkeep_that_lasts_the_turn()
    {
        var game = Start();
        Assert.Equal("2/4", PT(game, Play(game, "Sakura-Tribe Springcaller", "{3}{G}")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("", Pooled(game));
        Turn(game, P0, Step.Upkeep, Step.Draw, Step.Main1);
        Assert.Equal("G", Pooled(game));
        foreach (var step in new[] { Step.BeginCombat, Step.EndCombat, Step.Main2, Step.End }) Go(game, step);
        Assert.Equal("G", Pooled(game));
        Turn(game, P1);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Valeron_Wardens_draws_for_each_creature_of_yours_that_becomes_renowned()
    {
        var game = Start();
        var it = Play(game, "Valeron Wardens", "{2}{G}");
        var other = Put(game, "Topan Freeblade");
        Fight(game, [it, other]);
        Assert.Equal(("3/5", "3/3", "2-0"), (PT(game, it), PT(game, other), Flow(game)));
    }

    [Fact]
    public void Raph_and_Leo_untap_attackers_for_one_more_combat()
    {
        var game = Start(new Do("Raph & Leo, Sibling Rivals|Mine"));
        var it = Play(game, "Raph & Leo, Sibling Rivals", "{1}{R}{W}");
        var (mine, third, idle) = (Mine(game), Mine(game, 1, name: "Third"), Mine(game, name: "Idle"));
        Assert.Equal((2, "20:11", "2/4"), (Plays(game, P0, [it, mine, third]), Lives(game), PT(game, it)));
        Assert.Equal("Mine,Raph & Leo, Sibling Rivals,Third", Offer(game));
        Assert.Equal(Zone.Battlefield, In(game, idle));
    }

    [Fact]
    public void Karlach_readies_and_hones_the_attackers_of_the_first_combat()
    {
        var game = Start();
        var it = Play(game, "Karlach, Fury of Avernus", "{4}{R}");
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        Assert.Equal((2, "20:6"), (Plays(game, P0, [it, mine]), Lives(game)));
        Turn(game, P0);
        Tire(game, it, idle);
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        Assert.Equal(("UTT", "2/2 FirstStrike", false, false), (Turned(game, mine, it, idle), Is(game, mine), Has(game, it, "FirstStrike"), Has(game, idle, "FirstStrike")));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Aurelia_the_Warleader_untaps_all_your_creatures_the_first_time_she_attacks()
    {
        var game = Start();
        var it = Play(game, "Aurelia, the Warleader", "{2}{R}{R}{W}{W}");
        Assert.Equal("3/4 Flying,Haste,Vigilance", Is(game, it));
        var (mine, idle, foe, stone) = (Mine(game), Mine(game, name: "Idle"), Foe(game), Stone(game));
        Tire(game, idle, foe, stone);
        Declare(game, it, mine);
        Assert.Equal("UUUTT", Turned(game, it, mine, idle, foe, stone));
        Strike(game);
        Tire(game, idle);
        Declare(game, it, mine);
        Assert.Equal("UTT", Turned(game, it, mine, idle));
        Strike(game);
        Assert.Equal((2, "20:0"), (Plays(game, P0, [it, mine]), Lives(game)));
    }

    [Fact]
    public void Anzrag_untaps_your_creatures_for_another_combat_each_time_it_is_blocked()
    {
        var game = Start();
        var it = Play(game, "Anzrag, the Quake-Mole", "{2}{R}{G}");
        var (mine, idle) = (Mine(game), Mine(game, name: "Idle"));
        var (wall, second) = (Foe(game, 0, 8, "Wall"), Foe(game, 0, 8, "Second"));
        Tire(game, idle);
        Assert.Equal((3, "20:6"), (Plays(game, P0, [it, mine], (wall, it), (second, it)), Lives(game)));
    }

    [Fact]
    public void Anzrag_must_be_blocked_by_someone_each_combat_of_the_turn()
    {
        var game = Start();
        var it = Enter(game, "Anzrag, the Quake-Mole");
        var wall = Foe(game, 0, 9, "Wall");
        Declare(game, it);
        Assert.Equal("", Blocks(game));
        Strike(game);
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{R}{R}{G}{G}");
        for (var i = 0; i < 2; i++)
        {
            Declare(game, it);
            Assert.Equal("Wall", Blocks(game));
            Assert.False(Tapped(game, it));
            game.Emit(new CombatEnded());
        }
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("", Blocks(game));
        Assert.Equal(Zone.Battlefield, In(game, wall));
    }

    [Theory]
    [InlineData(4, 4, 2, "20:-4")]
    [InlineData(4, 3, 1, "20:9")]
    [InlineData(6, 0, 2, "20:-4")]
    public void Desert_Were_Worm_brings_another_combat_for_twelve_power(int mountains, int beside, int combats, string lives)
    {
        var game = Start();
        var it = Play(game, "Desert Were-Worm", "{4}{R}{R}");
        Assert.Equal("0/5", PT(game, it));
        for (var i = 0; i < mountains; i++) Put(game, "Mountain");
        Put(game, "Mountain", P1);
        var mine = Mine(game, beside);
        Assert.Equal($"{2 * mountains}/5", PT(game, it));
        Assert.Equal((combats, lives), (Plays(game, P0, [it, mine]), Lives(game)));
    }

    [Fact]
    public void Desert_Were_Worm_untaps_attackers_once_a_turn()
    {
        var game = Start();
        var it = Enter(game, "Desert Were-Worm");
        var (big, idle) = (Mine(game, 12), Mine(game, name: "Idle"));
        Tire(game, it, idle);
        Declare(game, big);
        Assert.Equal("UTT", Turned(game, big, it, idle));
        Strike(game);
        Declare(game, big);
        Assert.Equal("T", Turned(game, big));
    }

    [Fact]
    public void Raphael_Tag_Team_Tough_fights_on_after_the_first_hit_of_the_turn()
    {
        var game = Start();
        var it = Play(game, "Raphael, Tag Team Tough", "{4}{R}{R}");
        var (mine, foe, second) = (Mine(game), Foe(game), Foe(game, name: "Second"));
        Assert.Equal("5/6 Menace", Is(game, it));
        Assert.Equal((2, "20:6"), (Plays(game, P0, [it, mine]), Lives(game)));
        game.Emit(new Untapped(it));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Foe,Second", Blocks(game, (foe, it), (second, it)));
        Strike(game);
        Assert.Equal((true, "20:6"), (Tapped(game, it), Lives(game)));
    }

    [Fact]
    public void Godo_fetches_an_equipment_and_attacks_twice_with_the_Samurai()
    {
        var game = Start(new Do("Bonesplitter"));
        Top(game, Thing("Stone", "{1}", "Artifact"));
        var found = Top(game, "Bonesplitter");
        var it = Play(game, "Godo, Bandit Warlord", "{5}{R}");
        Assert.Equal((Zone.Battlefield, "Bonesplitter", "3/3", true), (In(game, found), Offer(game, "search"), PT(game, it), Shuffled(game)));
        var (samurai, mine) = (Mine(game, name: "Sam", type: "Samurai"), Mine(game));
        Assert.Equal((2, "20:8"), (Plays(game, P0, [it, samurai, mine]), Lives(game)));
        Turn(game, P0);
        var theirs = Foe(game, type: "Samurai");
        Tire(game, it, samurai, mine, theirs);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("UUTT", Turned(game, it, samurai, mine, theirs));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Necromancy_takes_a_creature_from_any_graveyard_and_lets_it_go_when_it_leaves(bool mine)
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 4, 4), mine ? P0 : P1);
        var it = Play(game, "Necromancy", "{2}{B}");
        Assert.Equal((P0, dead, "4/4", "Black Enchantment Aura"), (Whose(game, dead), game.State.Object(it).AttachedTo, PT(game, dead), Looks(game, it)));
        Turn(game, P0, Step.End, Step.Cleanup);
        Assert.Equal(Zone.Battlefield, In(game, dead));
        Dies(game, it);
        Assert.Equal((Zone.Graveyard, mine ? P0 : P1), (In(game, dead), game.State.Object(dead).Owner));
    }

    [Fact]
    public void Necromancy_cast_in_the_other_players_turn_is_sacrificed_in_the_cleanup()
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 4, 4), P1);
        Turn(game, P1);
        var it = Cast(game, "Necromancy");
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, dead));
        Go(game, Step.End);
        Assert.Equal("Battlefield,Battlefield", Zones(game, it, dead));
        Go(game, Step.Cleanup);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, dead));
    }

    [Theory]
    [InlineData("Necromancy", "{2}{B}")]
    [InlineData("Animate Dead", "{1}{B}")]
    [InlineData("Dance of the Dead", "{1}{B}")]
    public void What_cannot_be_enchanted_by_Necromancy_Animate_Dead_or_Dance_of_the_Dead_dies_again(string name, string mana)
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Named("White Knight") with { Name = "Dead" });
        var it = Play(game, name, mana);
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, dead));
        Assert.Contains(game.Log, x => x is ZoneMoved { To: Zone.Battlefield } back && back.Object == dead);
    }

    [Fact]
    public void Druid_Class_gains_life_for_lands_plays_two_and_makes_one_a_creature()
    {
        var game = Start(new Do("Forest"));
        var it = Play(game, "Druid Class", "{1}{G}");
        Tire(game, PlayLand(game, "Plains"));
        Put(game, "Plains", P1);
        Settle(game);
        Assert.Equal(21, Life(game));
        bool More() { game.Emit(new PriorityGiven(P0)); var land = Held(game, "Forest"); var can = CanCast(game, land); game.MoveToZone(land, Zone.Library); return can; }
        Assert.False(More());
        Assert.False(Offered(game, it, "{4}{G}", "level 3"));
        OnlyAsASorcery(game, it, "{2}{G}", "level 2");
        Pay(game, it, "{2}{G}", "level 2");
        Assert.True(More());
        var land = PlayLand(game, "Forest");
        Tire(game, land);
        Assert.Equal((22, false), (Life(game), More()));
        Pay(game, it, "{4}{G}", "level 3");
        Assert.Equal(("2/2 Colorless Creature Land Forest", true, "G"), (Looks(game, land), Has(game, land, "Haste"), TapsFor(game, land)));
        Put(game, "Plains");
        Turn(game, P1);
        Assert.Equal("3/3 Haste", Is(game, land));
    }

    [Theory]
    [InlineData("Plains", "")]
    [InlineData("Island", "Veiled Serpent")]
    public void Veiled_Serpent_is_a_creature_once_an_opponent_casts_and_attacks_only_where_there_is_an_Island(string land, string attacks)
    {
        var game = Start(new Do(), new Do("Foe"));
        var it = Play(game, "Veiled Serpent", "{2}{U}");
        Spell(game, "{1}");
        Assert.Equal("Blue Enchantment", Looks(game, it));
        Put(game, "Island");
        Put(game, land, P1);
        Spell(game, "{1}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal(("4/4 Blue Creature Serpent", 1), (Looks(game, it), game.State.Stack.Count));
        Settle(game);
        Spell(game, "{1}", by: P1, settle: false);
        game.CheckStateAndTriggers();
        Assert.Single(game.State.Stack);
        Settle(game);
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(attacks, Declare(game, it));
    }

    [Fact]
    public void Veiled_Serpent_is_cycled()
    {
        var game = Start();
        var it = Held(game, "Veiled Serpent");
        Pay(game, it, "{2}", "cycling");
        Assert.Equal((Zone.Graveyard, "1-1"), (In(game, it), Flow(game)));
    }

    [Fact]
    public void Princess_Yue_comes_back_as_the_land_Moon()
    {
        var game = Start();
        var it = Play(game, "Princess Yue", "{2}{U}");
        Assert.Equal("3/2 Blue Creature Ally Human Noble", Looks(game, it));
        Pay(game, it, "{T}", "scry");
        Assert.Equal("2", Scried(game));
        Dies(game, it);
        Assert.Equal(("Blue Land", true, P0), (Looks(game, it), Tapped(game, it), Whose(game, it)));
        Assert.Equal(("Moon", true), (game.State.Object(it).Card.Name, Now(game, it).Supertypes.Contains("Legendary")));
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}", "scry");
        Assert.Equal("2,2", Scried(game));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Princess_Yue_returns_to_whoever_controlled_her()
    {
        var game = Start();
        var it = Put(game, Named("Princess Yue"), P1);
        game.Emit(new ControlChanged(it, P0));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0), (In(game, it), Whose(game, it)));
    }

    [Fact]
    public void Elbrus_falls_off_and_becomes_Withengar_when_its_bearer_hits_a_player()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Elbrus, the Binding Blade // Withengar Unbound", "{7}");
        var (mine, foe) = (Mine(game), Foe(game, 1, 5));
        Pay(game, it, "{1}");
        Assert.Equal(("3/2", mine), (PT(game, mine), game.State.Object(it).AttachedTo));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((mine, "Colorless Artifact Equipment"), (game.State.Object(it).AttachedTo, Looks(game, it)));
        game.Emit(new Untapped(mine));
        Fight(game, [mine]);
        Assert.Equal((null, "2/2", "13/13 Black Creature Demon", "13/13 Flying,Intimidate,Trample"), (game.State.Object(it).AttachedTo, PT(game, mine), Looks(game, it), Is(game, it)));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Dance_of_the_Dead_raises_a_tapped_creature_that_untaps_for_mana_alone(bool pays, bool tapped)
    {
        var game = Start(new Do("Dead", yes: pays));
        var dead = Grave(game, Body("Dead", 2, 3), P1);
        var it = Play(game, "Dance of the Dead", "{1}{B}");
        Assert.Equal((P0, true, "3/4", dead), (Whose(game, dead), Tapped(game, dead), PT(game, dead), game.State.Object(it).AttachedTo));
        for (var i = 0; i < 2; i++) Put(game, "Swamp", P0);
        for (var i = 0; i < 2; i++) Put(game, "Swamp", P1);
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.True(Tapped(game, dead));
        Turn(game, P0, Step.Untap);
        Assert.True(Tapped(game, dead));
        Go(game, Step.Upkeep);
        Assert.Equal((tapped, pays ? 2 : 0), (Tapped(game, dead), game.State.Battlefield.Count(x => x.Card.Name == "Swamp" && x.Tapped)));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Dance_of_the_Dead_asks_whoever_controls_the_creature_and_has_that_player_sacrifice_it()
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 2, 3));
        var it = Play(game, "Dance of the Dead", "{1}{B}");
        for (var i = 0; i < 2; i++) Put(game, "Swamp", P1);
        game.Emit(new ControlChanged(dead, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.True(Tapped(game, dead));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Tapped(game, dead));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Animate_Dead_raises_a_creature_of_any_graveyard_a_little_weaker_until_it_leaves(bool mine)
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 4, 4), mine ? P0 : P1);
        Grave(game, Trick());
        var it = Play(game, "Animate Dead", "{1}{B}");
        Assert.Equal((P0, dead, "3/4", false, "Dead"), (Whose(game, dead), game.State.Object(it).AttachedTo, PT(game, dead), Tapped(game, dead), Offer(game)));
        Turn(game, P0, Step.End, Step.Cleanup);
        Assert.Equal(Zone.Battlefield, In(game, dead));
        Dies(game, it);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Fact]
    public void Animate_Dead_raises_nothing_once_it_has_left()
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 4, 4));
        var it = Cast(game, "Animate Dead", settle: false);
        ResolveTop(game);
        Assert.Equal(("Battlefield,Graveyard", 1), (Zones(game, it, dead), game.State.Stack.Count));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, dead));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Scythe_of_the_Wretched_takes_over_what_its_bearer_had_hurt(bool hurt)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Scythe of the Wretched", "{2}");
        var (mine, foe) = (Mine(game), Foe(game, 3, 6));
        Pay(game, it, "{4}");
        Assert.Equal("4/4", PT(game, mine));
        if (hurt) Hit(game, mine, foe, 1);
        else Hit(game, foe, mine, 1);
        Dies(game, foe);
        Assert.Equal(hurt ? (Zone.Battlefield, foe) : (Zone.Graveyard, mine), (In(game, foe), game.State.Object(it).AttachedTo.Value));
        if (hurt) Assert.Equal((P0, "5/8", "2/2"), (Whose(game, foe), PT(game, foe), PT(game, mine)));
    }

    [Fact]
    public void Scythe_of_the_Wretched_forgets_the_hurt_of_an_earlier_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 3, 6));
        Wear(game, "Scythe of the Wretched", mine);
        Hit(game, mine, foe, 1);
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal(Zone.Graveyard, In(game, foe));
    }

    [Fact]
    public void Eluge_floods_lands_as_it_enters_and_attacks_and_they_stay_Islands()
    {
        var game = Start(new Do("Mountain|Plains"));
        var (mountain, plains) = (Put(game, "Mountain"), Put(game, "Plains", P1));
        for (var i = 0; i < 3; i++) Put(game, "Island");
        for (var i = 0; i < 3; i++) Tire(game, game.State.Battlefield.Last(x => x.Card.Name == "Island" && !x.Tapped).Id);
        Tire(game, mountain);
        var it = Play(game, "Eluge, the Shoreless Sea", "{1}{U}{U}{U}");
        Assert.Equal(("4/4", 1, "Colorless Land Island Mountain", "RU"), (PT(game, it), Counters(game, mountain, "flood"), Looks(game, mountain), TapsFor(game, mountain)));
        Say(game, "", "Plains");
        Declare(game, it);
        Assert.Equal(("4/4", "Colorless Land Island Plains"), (PT(game, it), Looks(game, plains)));
        Dies(game, it);
        Assert.Equal("Colorless Land Island Mountain", Looks(game, mountain));
        Count(game, mountain, "flood", -1);
        Assert.Equal("Colorless Land Mountain", Looks(game, mountain));
    }

    [Theory]
    [InlineData(1, "{2}{U}{U}", "{2}{U}")]
    [InlineData(2, "{2}{U}{U}", "{2}")]
    [InlineData(3, "{2}{U}{U}", "{1}")]
    [InlineData(1, "{2}{R}", "{1}{R}")]
    public void Eluge_lowers_the_first_instant_or_sorcery_of_a_turn_by_a_blue_for_each_flooded_land_of_yours(int flooded, string cost, string pays)
    {
        var game = Start();
        Tire(game, Put(game, "Island"));
        Enter(game, "Eluge, the Shoreless Sea");
        foreach (var who in Enumerable.Repeat(P0, flooded - 1).Append(P1))
        {
            var land = Put(game, "Plains", who);
            Count(game, land, "flood", 1);
            Tire(game, land);
        }
        var bear = Held(game, Body("Beast", cost: cost));
        Assert.False(For(game, bear, pays));
        var it = Held(game, Trick(cost));
        foreach (var less in TooLittle(pays)) Assert.False(For(game, it, less));
        As(game, it, pays);
        Assert.False(For(game, Held(game, Trick(cost)), pays));
    }

    [Theory]
    [InlineData(1, 15)]
    [InlineData(2, 10)]
    [InlineData(3, 15)]
    public void Storm_of_Saruman_copies_only_the_second_spell_of_the_turn(int which, int life)
    {
        var game = Start(new Do("Foe"));
        Play(game, "Storm of Saruman", "{4}{U}{U}");
        Turn(game, P0);
        for (var i = 1; i < which; i++) Spell(game, "{1}");
        var foe = Foe(game, 2, 9);
        Say(game, "", "P1");
        As(game, "Lava Axe", "{4}{R}", settle: false);
        Assert.Equal(which == 2 ? 2 : 1, Waiting(game));
        Settle(game);
        Assert.Equal(life, Life(game, P1));
        Assert.Equal(0, Damage(game, foe));
    }

    [Fact]
    public void Storm_of_Saruman_makes_a_token_of_a_legendary_permanent_spell_that_is_not_legendary()
    {
        var game = Start(new Do("Foe"));
        Enter(game, "Storm of Saruman");
        Spell(game, "{1}");
        var it = As(game, Body("Yargle", 9, 3, "Frog", "{4}{B}") with { Supertypes = ["Legendary"] }, "{4}{B}");
        var token = Tokens(game).Single().Id;
        Assert.Equal((Zone.Battlefield, "9/3 Black Creature Frog", false, true), (In(game, it), Looks(game, token), Now(game, token).Supertypes.Contains("Legendary"), Now(game, it).Supertypes.Contains("Legendary")));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal((1, 2), (Tokens(game).Count, game.P1().Graveyard.Count));
    }

    [Theory]
    [InlineData("Foe", 2)]
    [InlineData("P1", 0)]
    public void Storm_of_Saruman_may_aim_the_copy_anew(string aim, int damage)
    {
        var game = Start(new Do("P1"));
        Enter(game, "Storm of Saruman");
        var foe = Foe(game, 2, 9);
        Spell(game, "{1}");
        As(game, "Shock", "{R}", settle: false);
        game.CheckStateAndTriggers();
        Say(game, "", aim);
        Settle(game);
        Assert.Equal((damage, 16 + damage), (Damage(game, foe), Life(game, P1)));
    }

    [Theory]
    [InlineData(true, "Graveyard")]
    [InlineData(false, "Battlefield")]
    public void Storm_of_Saruman_is_warded(bool less, string zone)
    {
        var game = Start(null, new Do("Storm of Saruman"));
        var it = Enter(game, "Storm of Saruman");
        As(game, Held(game, "Disenchant", P1), less ? "{4}{W}" : "{3}{W}", by: P1, left: less ? 3 : 2);
        Assert.Equal(zone, Zones(game, it));
    }

    [Fact]
    public void Infinite_Coursework_taps_a_creature_silences_it_and_leaves_it_unprepared()
    {
        var game = Start(new Do("Studious First-Year // Rampant Growth"));
        var foe = Put(game, Named("Studious First-Year // Rampant Growth"), P1);
        game.Emit(new ChoiceRecorded(foe, Game.PreparedChoice, "true"));
        Assert.True(Game.IsPrepared(game.State.Object(foe)));
        var flier = Foe(game, keywords: "Flying");
        var it = Play(game, "Infinite Coursework", "{2}{U}");
        Assert.Equal((true, false, foe), (Tapped(game, foe), Game.IsPrepared(game.State.Object(foe)), game.State.Object(it).AttachedTo));
        Tire(game, flier);
        Turn(game, P1, Step.Untap);
        Assert.Equal("TU", Turned(game, foe, flier));
        Wear(game, "Infinite Coursework", flier);
        Assert.Equal("2/2", Is(game, flier));
    }

    [Fact]
    public void Tombstone_Stairwell_raises_a_zombie_for_each_dead_creature_each_upkeep_and_fells_them_each_end_step()
    {
        var game = Start();
        for (var i = 0; i < 2; i++) Grave(game, Body("Dead"));
        Grave(game, Trick());
        for (var i = 0; i < 3; i++) Grave(game, Body("Dead"), P1);
        var it = Play(game, "Tombstone Stairwell", "{2}{B}{B}");
        var other = Token(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((3, 3), (Tokens(game).Count, Tokens(game, P1).Count));
        var spawn = Tokens(game, P1)[0];
        Assert.Equal(("Tombspawn", "2/2 Black Creature Zombie", "2/2 Haste"), (spawn.Card.Name, Looks(game, spawn.Id), Is(game, spawn.Id)));
        Go(game, Step.End);
        Assert.Equal((other, 0), (Tokens(game).Single().Id, Tokens(game, P1).Count));
        for (var i = 0; i < 2; i++) Put(game, "Swamp");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 3, 1), (Tokens(game).Count, Tokens(game, P1).Count, Counters(game, it, "age")));
        Dies(game, it);
        Assert.Equal((1, 0), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Tombstone_Stairwell_gives_way_to_another_world_and_does_nothing_once_gone()
    {
        var game = Start();
        Grave(game, Body("Dead"));
        var it = Enter(game, "Tombstone Stairwell");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Graveyard, 0), (In(game, it), Tokens(game).Count));
        Begin(game, Step.Main1);
        var second = Enter(game, "Tombstone Stairwell");
        var world = Cast(game, "Eye of Singularity");
        Assert.Equal("Graveyard,Battlefield", Zones(game, second, world));
    }

    [Fact]
    public void Saproling_Burst_trades_fade_counters_for_Saprolings_that_shrink_with_it_and_die_with_it()
    {
        var game = Start();
        var it = Play(game, "Saproling Burst", "{4}{G}");
        Assert.Equal(7, Counters(game, it, "fade"));
        Pay(game, it, "", "saproling");
        var first = Tokens(game).Single().Id;
        Assert.Equal((6, "6/6 Green Creature Saproling"), (Counters(game, it, "fade"), Looks(game, first)));
        Begin(game, Step.Upkeep, P1);
        Begin(game, Step.Upkeep);
        Pay(game, it, "", "saproling");
        Assert.Equal((4, "4/4", 2), (Counters(game, it, "fade"), PT(game, first), Tokens(game).Count));
        var other = Token(game);
        Count(game, first, "+1/+1", 2);
        Count(game, first, "regeneration-shield", 1);
        Dies(game, it);
        Assert.Equal(other, Tokens(game).Single().Id);
    }

    [Fact]
    public void Saproling_Burst_fades_away()
    {
        var game = Start();
        var it = Enter(game, "Saproling Burst");
        Count(game, it, "fade", -7);
        Assert.Empty(Abilities(game, it));
        Assert.Equal(Zone.Battlefield, In(game, it));
        Begin(game, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("A", "Graveyard,Battlefield,Battlefield")]
    [InlineData("B", "Battlefield,Graveyard,Battlefield")]
    public void Drop_of_Honey_destroys_the_weakest_creature_your_choice_of_a_tie(string wants, string zones)
    {
        var game = Start(new Do(wants));
        var (a, b, strong) = (Foe(game, 1, 1, "A", keywords: "Shroud"), Mine(game, 1, 5, "B"), Foe(game, 3, 1, "Strong"));
        Say(game, "", wants, P1);
        var it = Play(game, "Drop of Honey", "{G}");
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, a, b, strong));
        Begin(game, Step.Upkeep);
        Assert.Equal((zones, Zone.Battlefield), (Zones(game, a, b, strong), In(game, it)));
    }

    [Fact]
    public void Drop_of_Honey_cannot_be_survived_by_regeneration_and_dries_up_without_creatures()
    {
        var game = Start();
        var skeleton = Put(game, "Drudge Skeletons", P1);
        var it = Enter(game, "Drop of Honey");
        Use(game, skeleton, by: P1);
        var strong = Foe(game, 9, 9, "Indestructible", keywords: "Indestructible");
        Begin(game, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", Zone.Battlefield), (Zones(game, skeleton, strong), In(game, it)));
        Begin(game, Step.Upkeep);
        Assert.Equal("Battlefield", Zones(game, strong));
        game.MoveToZone(strong, Zone.Exile);
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Eye_of_Singularity_destroys_all_of_a_name_but_basic_lands_as_it_enters()
    {
        var game = Start();
        ObjectId[] twins = [Mine(game, name: "Twin"), Foe(game, name: "Twin"), Put(game, "Drudge Skeletons"), Put(game, "Drudge Skeletons", P1), Mine(game, name: "One"), Put(game, "Plains"), Put(game, "Plains", P1), Put(game, "Wasteland"), Put(game, "Wasteland")];
        Use(game, twins[2]);
        Tire(game, twins[5..]);
        Play(game, "Eye of Singularity", "{3}{W}");
        Assert.Equal("Graveyard,Graveyard,Graveyard,Graveyard,Battlefield,Battlefield,Battlefield,Graveyard,Graveyard", Zones(game, twins));
    }

    [Fact]
    public void Eye_of_Singularity_keeps_only_the_newest_of_a_name()
    {
        var game = Start();
        var it = Enter(game, "Eye of Singularity");
        var (old, other, plains) = (Put(game, "Drudge Skeletons", P1), Foe(game), Put(game, "Plains"));
        Settle(game);
        Use(game, old, by: P1);
        var anew = Cast(game, "Drudge Skeletons");
        PlayLand(game, "Plains");
        Assert.Equal("Graveyard,Battlefield,Battlefield,Battlefield,Battlefield", Zones(game, old, anew, other, plains, it));
    }

    [Theory]
    [InlineData(true, "Vampire", "Graveyard")]
    [InlineData(false, "Vampire", "Graveyard")]
    [InlineData(true, "Bear", "Battlefield")]
    public void Wooden_Stake_destroys_a_Vampire_that_blocks_or_is_blocked_before_damage(bool attacks, string type, string zone)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Wooden Stake", "{2}");
        var mine = Mine(game, 1, 1);
        Pay(game, it, "{1}");
        Assert.Equal("2/1", PT(game, mine));
        var foe = Put(game, Named("Drudge Skeletons") with { Subtypes = [type], Toughness = 9 }, P1);
        Use(game, foe, by: P1);
        if (!attacks) Turn(game, P1);
        Declare(game, attacks ? mine : foe);
        Blocks(game, attacks ? (foe, mine) : (mine, foe));
        Assert.Equal((zone, Zone.Battlefield), (Zones(game, foe), In(game, mine)));
    }

    [Fact]
    public void Niv_Mizzet_Reborn_takes_a_card_of_each_color_pair_from_ten()
    {
        var game = Start(new Do("WU2"));
        foreach (var (name, cost) in new[] { ("Deep", "{R}{W}"), ("Gray", "{2}"), ("GU", "{3}{G}{U}"), ("RG", "{R}{G}"), ("WUB", "{W}{U}{B}"), ("UB", "{U}{B}"), ("WU2", "{W}{U}"), ("Mono", "{W}"), ("WU1", "{W}{U}") })
            Top(game, name == "GU" ? Trick(cost, "Instant", name) : Body(name, cost: cost));
        Top(game, "Forest");
        Top(game, "Volcanic Island");
        var it = Play(game, "Niv-Mizzet Reborn", "{W}{U}{B}{R}{G}");
        Assert.Equal(("6/6 Flying", "GU,RG,UB,WU2", "Deep", "Forest,Gray,Mono,Volcanic Island,WU1,WUB"), (Is(game, it), HandOf(game), Topmost(game), Bottoms(game, 6)));
    }

    [Fact]
    public void Niv_Mizzet_Reborn_finds_all_ten_pairs()
    {
        var game = Start();
        foreach (var pair in "WU WB UB UR BR BG RG RW GW GU".Split(' '))
            Top(game, Body(pair, cost: $"{{{pair[0]}}}{{{pair[1]}}}"));
        Enter(game, "Niv-Mizzet Reborn");
        Assert.Equal((10, 40), (Hand(game), Library(game)));
    }

    [Fact]
    public void Queens_Bay_Paladin_brings_back_a_Vampire_for_life_and_it_is_exiled_when_it_dies()
    {
        var game = Start(new Do("Bat|Count"));
        var (bat, count, bear) = (Grave(game, Body("Bat", type: "Vampire", cost: "{3}{B}")), Grave(game, Body("Count", type: "Vampire", cost: "{1}{B}")), Grave(game, Body("Bear")));
        Grave(game, Body("Theirs", type: "Vampire"), P1);
        var it = Play(game, "Queen's Bay Paladin", "{3}{B}{B}");
        Assert.Equal(("5/4", "Battlefield,Graveyard,Graveyard", 16, 1, "Bat,Count"), (PT(game, it), Zones(game, bat, count, bear), Life(game), Counters(game, bat, "finality"), Offer(game)));
        Dies(game, bat);
        Assert.Equal(Zone.Exile, In(game, bat));
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, 14), (In(game, count), Life(game)));
        Say(game, "", "none");
        game.Emit(new CombatEnded());
        Dies(game, it);
        Begin(game, Step.Main2);
        Cast(game, "Queen's Bay Paladin");
        Assert.Equal((Zone.Graveyard, 14), (In(game, it), Life(game)));
    }

    [Fact]
    public void Zurgo_and_Ojutai_dig_three_deep_once_for_all_Dragons_that_hit_and_may_call_one_back()
    {
        var game = Start(new Do("Hound|Drake"), new Do("Zurgo and Ojutai"));
        var it = Play(game, "Zurgo and Ojutai", "{2}{U}{R}{W}");
        Assert.Equal("4/4 Flying,Haste,Hexproof", Is(game, it));
        var (drake, mine, idle) = (Mine(game, name: "Drake", type: "Dragon"), Mine(game), Mine(game, name: "Idle", type: "Dragon"));
        Deck(game, "Ox:3 Hound:2 Cat:1 Deep:5");
        Fight(game, [it, drake, mine]);
        Assert.Equal(("20:12", "Drake,Hound", "Deep", "Cat,Ox"), (Lives(game), HandOf(game), Topmost(game), Bottoms(game, 2)));
        Assert.Contains("Drake,Zurgo and Ojutai", Offers(game));
        Assert.Equal("Battlefield,Battlefield,Battlefield,Hand", Zones(game, it, mine, idle, drake));
        Turn(game, P1);
        Assert.False(Has(game, it, "Hexproof"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Zurgo_and_Ojutai_hit_battles_in_combat_too_and_may_keep_their_Dragon(bool combat)
    {
        var game = Start(new Do("Ox", no: "return"));
        var it = Enter(game, "Zurgo and Ojutai");
        var siege = Put(game, Thing("Siege", "{2}", "Battle"), P1);
        Count(game, siege, "defense", 9);
        Deck(game, "Ox:3");
        game.DealDamage(it, TargetRef.Of(siege), 4, combat);
        Settle(game);
        Assert.Equal((combat ? "Ox" : "", Zone.Battlefield), (HandOf(game), In(game, it)));
    }

    [Theory]
    [InlineData(0, "{5}{G}")]
    [InlineData(2, "{3}{G}")]
    [InlineData(6, "{G}")]
    public void Cantankerous_Keepers_cost_less_for_Elves_and_take_every_Elf_of_four(int elves, string mana)
    {
        var game = Start();
        for (var i = 0; i < elves; i++) Mine(game, type: "Elf");
        Foe(game, type: "Elf");
        Deck(game, "Ox:3 Rune:1:Instant Deep:9");
        Top(game, Body("Elf1", type: "Elf"));
        Top(game, Body("Elf2", type: "Elf"));
        var it = Play(game, "Cantankerous Keepers", mana);
        Assert.Equal(("4/3", "Elf1,Elf2", "Ox,Rune", "Deep"), (PT(game, it), HandOf(game), GraveOf(game), Topmost(game)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard,Battlefield", "Ox")]
    [InlineData(false, "Library,Library,Library", "")]
    public void Rampant_Frogantua_mills_what_it_dealt_and_keeps_the_lands(bool yes, string zones, string grave)
    {
        var game = Start(new Do("Island|Plains", yes: yes));
        var milled = Deck(game, "Island Ox:3 Plains Swamp");
        var it = Play(game, "Rampant Frogantua", "{2}{G}");
        Assert.Equal("3/3 Trample", Is(game, it));
        Fight(game, [it]);
        Assert.Equal((zones, grave, yes ? "Swamp" : "Island"), (Zones(game, milled[..3]), GraveOf(game), Topmost(game)));
        if (yes) Assert.Equal("TT", Turned(game, milled[0], milled[2]));
    }

    [Fact]
    public void Rampant_Frogantua_cannot_mill_more_than_there_is()
    {
        var game = Start(new Do("Island"));
        foreach (var id in game.P0().Library.ToList()) game.MoveToZone(id, Zone.Exile);
        Deck(game, "Island Island");
        Fight(game, [Enter(game, "Rampant Frogantua")]);
        Assert.Equal((2, 0), (Library(game), On(game, "Island")));
    }



    [Theory]
    [InlineData("Stone", Zone.Hand)]
    [InlineData("none", Zone.Battlefield)]
    public void Nobody_returns_another_artifact_of_yours_and_scries(string wants, Zone zone)
    {
        var game = Start();
        var (stone, theirs) = (Stone(game), Stone(game, P1, "Theirs"));
        Charm(game);
        Say(game, "target", wants);
        var it = Play(game, "Nobody", "{1}{U}{R}");
        Assert.Equal(("3/2 Blue Red Artifact Creature Hero Human", zone, "1", Zone.Battlefield), (Looks(game, it), In(game, stone), Scried(game), In(game, theirs)));
        Assert.Equal("Stone", Offers(game)[0]);
    }

    [Theory]
    [InlineData(true, "Rune of Speed", true)]
    [InlineData(false, "Rune of Might", false)]
    public void Runeforge_Champion_finds_a_Rune_in_library_or_graveyard_and_makes_Runes_cost_one(bool library, string found, bool shuffled)
    {
        var game = Start(new Do("Rune of Speed|Rune of Might|Mine", no: library ? null : "library too"));
        var (speed, might) = (Top(game, "Rune of Speed"), Grave(game, "Rune of Might"));
        Grave(game, Charm());
        var it = Play(game, "Runeforge Champion", "{2}{W}");
        Assert.Equal(("2/3", found, shuffled), (PT(game, it), HandOf(game), Shuffled(game)));
        Assert.DoesNotContain("Charm", string.Join(",", Offers(game)));
        Mine(game);
        Assert.False(For(game, Held(game, Body("Ox", cost: "{1}{G}")), "{1}"));
        As(game, library ? speed : might, "{1}");
        Assert.Equal(1, On(game, found));
        Dies(game, it);
        Assert.False(For(game, Held(game, found), "{1}"));
    }

    static CardDefinition Charm() => Thing("Charm", "{1}{W}", "Enchantment");

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ajanis_Aid_finds_its_Ajani_in_library_or_graveyard(bool library)
    {
        var game = Start(new Do(no: library ? null : "library too"));
        var ajani = library ? Top(game, "Ajani, Valiant Protector") : Grave(game, "Ajani, Valiant Protector");
        Grave(game, "Ajani Goldmane");
        Play(game, "Ajani's Aid", "{2}{G}{W}");
        Assert.Equal((Zone.Hand, 1, library), (In(game, ajani), Hand(game), Shuffled(game)));
    }

    [Fact]
    public void Ajanis_Aid_stops_the_combat_damage_of_any_one_creature_for_the_turn()
    {
        var game = Start(new Do("Foe", no: "search"));
        var it = Enter(game, "Ajani's Aid");
        Turn(game, P1);
        var (foe, other) = (Foe(game, 3, keywords: "Hexproof"), Foe(game, 2, name: "Other"));
        Declare(game, foe, other);
        Pay(game, it);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Strike(game);
        Assert.Equal(18, Life(game));
        Hit(game, foe, P0, 1, false);
        Assert.Equal(17, Life(game));
        Turn(game, P1, Step.Untap, Step.Main1);
        Fight(game, [foe]);
        Assert.Equal(14, Life(game));
    }

    [Theory]
    [InlineData(true, "Two")]
    [InlineData(false, "One")]
    public void Delivery_Moogle_finds_a_cheap_artifact_in_library_or_graveyard(bool library, string found)
    {
        var game = Start(new Do("Two|One", no: library ? null : "library too"));
        Top(game, Thing("Two", "{2}", "Artifact"));
        Top(game, Thing("Three", "{3}", "Artifact"));
        Grave(game, Thing("One", "{1}", "Artifact"));
        Grave(game, Thing("Rune", "{1}", "Instant"));
        var it = Play(game, "Delivery Moogle", "{3}{W}");
        Assert.Equal(("3/2 Flying", found, library), (Is(game, it), HandOf(game), Shuffled(game)));
        Assert.DoesNotContain("Three", string.Join(",", Offers(game)));
        Assert.DoesNotContain("Rune", string.Join(",", Offers(game)));
    }

    [Theory]
    [InlineData(false, "17:20")]
    [InlineData(true, "20:17")]
    public void Caustic_Bronco_takes_the_top_card_for_life_yours_unless_it_is_saddled(bool saddled, string lives)
    {
        var game = Start(new Do("Mine|Small"));
        var it = Play(game, "Caustic Bronco", "{1}{B}");
        var small = Mine(game, 1, name: "Small");
        Deck(game, "Ox:3");
        Assert.False(Offered(game, it, "", "saddle"));
        var mine = Mine(game);
        OnlyAsASorcery(game, it, "", "saddle");
        if (saddled) Pay(game, it, "", "saddle");
        Assert.Equal(saddled ? "TT" : "UU", Turned(game, small, mine));
        Declare(game, it);
        Assert.Equal(("Ox", lives, "2/2"), (HandOf(game), Lives(game), PT(game, it)));
    }

    [Theory]
    [InlineData("Ox", true)]
    [InlineData("Dead", false)]
    public void Invasion_of_Ikoria_puts_a_nonhuman_of_up_to_X_onto_the_battlefield(string wants, bool library)
    {
        var game = Start(new Do(wants, no: library ? null : "library too", number: 3));
        Deck(game, "Ox:3 Big:4");
        Top(game, Body("Man", type: "Human"));
        Grave(game, Body("Dead"));
        Grave(game, Body("Dead Man", type: "Human Warrior"));
        Grave(game, Body("Theirs"), P1);
        var it = Held(game, "Invasion of Ikoria // Zilortha, Apex of Ikoria");
        As(game, it, "{3}{G}{G}");
        Assert.Equal((1, library, 6), (On(game, wants), Shuffled(game), Counters(game, it, "defense")));
        var offers = string.Join(",", Offers(game));
        Assert.DoesNotContain("Man", offers);
        Assert.DoesNotContain("Big", offers);
        Assert.DoesNotContain("Theirs", offers);
    }

    [Theory]
    [InlineData(true, "20:6", 0)]
    [InlineData(false, "20:16", 8)]
    public void Zilortha_Apex_of_Ikoria_lets_nonhumans_deal_damage_past_their_blockers(bool yes, string lives, int damage)
    {
        var game = Start();
        var it = Put(game, "Invasion of Ikoria // Zilortha, Apex of Ikoria");
        Settle(game);
        Defeat(game, it);
        Assert.Equal(("8/8 Green Creature Dinosaur", "8/8 Reach"), (Looks(game, it), Is(game, it)));
        var (man, free, beast) = (Mine(game, 5, name: "Man", type: "Human"), Mine(game, 4, name: "Free"), Mine(game, 2, name: "Beast"));
        var walls = Enumerable.Range(0, 3).Select(i => Foe(game, 0, 20, "Wall" + i)).ToArray();
        if (!yes) Of(game).Picks["assign"] = "no";
        Fight(game, [it, man, free, beast], (walls[0], it), (walls[1], man), (walls[2], beast));
        Assert.Equal((lives, damage, 5), (Lives(game), Damage(game, walls[0]), Damage(game, walls[1])));
    }

    [Theory]
    [InlineData("end")]
    [InlineData("dies")]
    [InlineData("bounced")]
    public void Moira_and_Teshar_bring_back_a_permanent_for_a_historic_spell_until_the_end_step(string how)
    {
        var game = Start(new Do("Dead"));
        var it = Play(game, "Moira and Teshar", "{3}{W}{B}");
        var dead = Grave(game, Body("Dead", 3, 3));
        Grave(game, "Swamp");
        Grave(game, Trick());
        Spell(game, "{1}");
        Assert.Equal(Zone.Graveyard, In(game, dead));
        Spell(game, "{1}", "Artifact");
        Assert.Equal(("4/5 Flying", "3/3 Haste", "Dead"), (Is(game, it), Is(game, dead), Offer(game)));
        if (how == "dies") Dies(game, dead);
        else if (how == "bounced") { game.MoveToZone(dead, Zone.Hand); Settle(game); }
        else
        {
            Go(game, Step.Main2);
            Assert.Equal(Zone.Battlefield, In(game, dead));
            Go(game, Step.End);
        }
        Assert.Equal((Zone.Exile, Zone.Battlefield), (In(game, dead), In(game, it)));
    }

    [Fact]
    public void Fang_Fearless_lCie_draws_once_a_turn_as_cards_leave_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Fang, Fearless l'Cie // Ragnarok, Divine Deliverance", "{2}{B}");
        Assert.Equal("2/3", PT(game, it));
        ObjectId[] dead = [Grave(game, Trick()), Grave(game, Trick()), Grave(game, Trick()), Grave(game, Trick(), P1)];
        void Leave(ObjectId id) { game.MoveToZone(id, Zone.Exile); Settle(game); }
        Leave(dead[3]);
        Assert.Equal(("0-0", 20), (Flow(game), Life(game)));
        Leave(dead[0]);
        Leave(dead[1]);
        Assert.Equal(("1-0", 19), (Flow(game), Life(game)));
        Turn(game, P1);
        Leave(dead[2]);
        Assert.Equal(("2-0", 18), (Flow(game), Life(game)));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("Forest", "Forest")]
    public void Vanille_Cheerful_lCie_mills_two_and_returns_a_permanent_card(string wants, string hand)
    {
        var game = Start(new Do(wants));
        Deck(game, "Rune:1:Instant Forest Deep:1");
        Grave(game, Body("Ox"));
        var it = Play(game, "Vanille, Cheerful l'Cie // Ragnarok, Divine Deliverance", "{3}{G}");
        Assert.Equal(("3/2", hand, "Forest,Ox", "Deep"), (PT(game, it), HandOf(game), Offer(game), Topmost(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fang_and_Vanille_meld_into_Ragnarok_which_destroys_and_raises_as_it_dies(bool pays)
    {
        var game = Start(new Do("Foe|Dead"));
        var vanille = Put(game, "Vanille, Cheerful l'Cie // Ragnarok, Divine Deliverance");
        Settle(game);
        foreach (var id in game.P0().Hand.ToList()) game.MoveToZone(id, Zone.Exile);
        void Lands() { foreach (var land in new[] { "Swamp", "Forest", "Forest", "Forest", "Forest" }) Put(game, land); }
        Lands();
        Turn(game, P0, Step.Main1);
        Assert.Equal(5, game.State.Battlefield.Count(x => x.Card.IsLand && !x.Tapped));
        var fang = Put(game, "Fang, Fearless l'Cie // Ragnarok, Divine Deliverance");
        if (!pays) foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Emit(new Tapped(land.Id));
        Turn(game, P0, Step.Main1);
        if (!pays)
        {
            Assert.Equal("Battlefield,Battlefield", Zones(game, fang, vanille));
            return;
        }
        var it = game.State.Battlefield.Single(x => x.Card.Name == "Ragnarok, Divine Deliverance").Id;
        Assert.Equal(("7/6 Haste,Menace,Reach,Trample,Vigilance", 5, 0), (Is(game, it), game.State.Battlefield.Count(x => x.Card.IsLand && x.Tapped), On(game, "Fang, Fearless l'Cie")));
        var (foe, dead) = (Foe(game), Grave(game, Body("Dead")));
        Grave(game, Legend("King", "{1}"));
        Say(game, "", "Foe|Dead");
        Dies(game, it);
        Assert.Equal("Graveyard,Battlefield,Graveyard,Graveyard", Zones(game, foe, dead, fang, vanille));
        Assert.DoesNotContain(Offers(game), x => x.Contains("King"));
    }

    [Fact]
    public void Gonti_takes_one_of_four_face_down_for_you_to_cast_with_any_mana_even_when_he_is_gone()
    {
        var game = Start(new Do("Hound"));
        Deck(game, "Ox:3", P1);
        var hound = Top(game, Body("Hound", 4, 3, cost: "{W}{U}"), P1);
        Deck(game, "Cat:1 Rune:1:Instant", P1);
        var it = Play(game, "Gonti, Lord of Luxury", "{2}{B}{B}");
        Assert.Equal(("2/3 Deathtouch", Zone.Exile, true, "Cat,Ox,Rune", "Cat,Hound,Ox,Rune"), (Is(game, it), In(game, hound), game.State.Object(hound).FaceDown, Bottoms(game, 3, P1), Offer(game)));
        Assert.Equal((true, false), (game.State.Object(hound).IsKnownTo(P0), game.State.Object(hound).IsKnownTo(P1)));
        Dies(game, it);
        Turn(game, P1);
        Assert.False(For(game, hound, "{W}{U}"));
        Turn(game, P0);
        Assert.False(For(game, hound, "{R}"));
        As(game, hound, "{R}{R}");
        Assert.Equal((Zone.Battlefield, P0, "4/3"), (In(game, hound), Whose(game, hound), PT(game, hound)));
    }

    [Theory]
    [InlineData(3, Zone.Battlefield)]
    [InlineData(2, Zone.Hand)]
    public void Part_in_Friendship_finds_the_next_creature_once_a_turn(int lands, Zone zone)
    {
        var game = Start();
        Play(game, "Part in Friendship", "{4}{G}");
        for (var i = 0; i < lands; i++) Put(game, "Plains");
        var cards = Deck(game, "Forest Rune:1:Instant Ox:3 Hound:1");
        Dies(game, Token(game));
        Dies(game, Foe(game));
        Assert.Equal("Forest", Topmost(game));
        Dies(game, Mine(game));
        Assert.Equal((zone, "Hound", "Forest,Rune"), (In(game, cards[2]), Topmost(game), Bottoms(game, 2)));
        Dies(game, Mine(game));
        Assert.Equal(Zone.Library, In(game, cards[3]));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(Zone.Battlefield, In(game, cards[3]));
    }

    [Theory]
    [InlineData(true, "Aura,Crown,Mace,Sir", "Crown")]
    [InlineData(false, null, "")]
    public void Acclaimed_Contender_digs_five_deep_beside_another_Knight(bool knight, string offer, string hand)
    {
        var game = Start(new Do("Crown|Mace"));
        if (knight) Mine(game, type: "Knight");
        else Foe(game, type: "Knight");
        foreach (var card in new[] { Body("Deep", type: "Knight"), Thing("Stone", "{1}", "Artifact"), Thing("Aura", "{1}", "Enchantment") with { Subtypes = ["Aura"] }, Thing("Mace", "{1}", "Artifact") with { Subtypes = ["Equipment"] }, Thing("Crown", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, Body("Sir", type: "Knight") })
            Top(game, card);
        var it = Play(game, "Acclaimed Contender", "{2}{W}");
        Assert.Equal(("3/3", offer, hand, knight ? "Deep" : "Sir"), (PT(game, it), Offer(game), HandOf(game), Topmost(game)));
        if (knight) Assert.Equal("Aura,Mace,Sir,Stone", Bottoms(game, 4));
    }

    [Theory]
    [InlineData("Ox", true, "Ox", 20)]
    [InlineData("Charm", true, "Charm", 20)]
    [InlineData("none", false, "", 24)]
    public void Blossom_Prancer_finds_a_creature_or_enchantment_or_gains_four(string wants, bool yes, string hand, int life)
    {
        var game = Start(new Do(yes: yes));
        Deck(game, "Ox:3 Charm:2:Enchantment Rune:1:Instant Forest Plains Deep:1");
        Say(game, "", yes ? wants : "no");
        var it = Play(game, "Blossom Prancer", "{3}{G}{G}");
        Assert.Equal(("4/4 Reach", hand, life, "Deep"), (Is(game, it), HandOf(game), Life(game), Topmost(game)));
        Assert.Equal(string.Join(",", "Charm,Forest,Ox,Plains,Rune".Split(',').Where(x => x != hand)), Bottoms(game, yes ? 4 : 5));
        if (yes) Assert.Equal("Charm,Ox", Offer(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Songbirds_Blessing_reveals_an_Aura_for_battlefield_or_hand(bool yes)
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        var cards = Deck(game, "Ox:3 Charm:2:Enchantment");
        game.Emit(new LibraryShuffled(P0, game.P0().Library));
        var aura = Put(game, "Holy Strength", zone: Zone.Library);
        game.Emit(new LibraryShuffled(P0, [cards[0], cards[1], aura, .. game.P0().Library.Where(x => x != cards[0] && x != cards[1] && x != aura)]));
        var it = Play(game, "Songbirds' Blessing", "{3}{W}");
        Assert.Equal(mine, game.State.Object(it).AttachedTo);
        if (!yes) Say(game, "onto the battlefield", "no");
        Declare(game, other);
        Assert.Equal(Zone.Library, In(game, aura));
        game.Emit(new CombatEnded());
        Declare(game, mine);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, yes ? "3/4" : "2/2", "Charm,Ox"), (In(game, aura), PT(game, mine), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData(true, "Battlefield,Graveyard", "Big,Rune")]
    [InlineData(false, "Library,Battlefield", null)]
    public void Industrial_Advancement_trades_a_creature_for_one_among_its_mana_value_of_cards(bool yes, string zones, string rest)
    {
        var game = Start(new Do("Old|Ox", yes: yes));
        Play(game, "Industrial Advancement", "{3}{R}");
        var cards = Deck(game, "Rune:1:Instant Ox:7 Big:3 Hound:1");
        var old = Mine(game, name: "Old", cost: "{2}{G}");
        Count(game, old, "+1/+1", 2);
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, old));
        Turn(game, P0, Step.End);
        Assert.Equal((zones, yes ? "Hound" : "Rune"), (Zones(game, cards[1], old), Topmost(game)));
        if (yes) Assert.Equal((rest, "Big,Ox"), (Bottoms(game, 2), Offer(game)));
    }

    [Theory]
    [InlineData("Bonesplitter", true)]
    [InlineData("Bonesplitter", false)]
    [InlineData("Holy Strength", true)]
    public void Armored_Skyhunter_puts_an_Aura_or_equipment_into_play_and_may_put_it_on(string wants, bool attach)
    {
        var game = Start(new Do(wants + "|Mine", no: attach ? null : "attach"));
        var it = Play(game, "Armored Skyhunter", "{3}{W}");
        var mine = Mine(game);
        Foe(game);
        Deck(game, "Ox:3 Stone:1:Artifact Rune:1:Instant Forest Deep:1");
        var (aura, blade) = (Top(game, "Holy Strength"), Top(game, "Bonesplitter"));
        Declare(game, it);
        Assert.Equal("3/3 Flying", Is(game, it));
        Assert.Equal((wants == "Bonesplitter" ? "Library,Battlefield" : "Battlefield,Library", wants == "Bonesplitter" ? attach ? "4/2" : "2/2" : "3/4", "Deep"), (Zones(game, aura, blade), PT(game, mine), Topmost(game)));
        Assert.Equal(wants == "Bonesplitter" ? "Forest,Holy Strength,Ox,Rune,Stone" : "Bonesplitter,Forest,Ox,Rune,Stone", Bottoms(game, 5));
        Assert.Contains("Bonesplitter,Holy Strength", Offers(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Tajuru_Paragon_digs_for_its_creature_types_when_kicked(bool kicked)
    {
        var game = Start(new Do("Wiz", yes: kicked));
        foreach (var type in new[] { "Deep:Elf", "Bear:Bear", "Wiz:Wizard", "Cle:Cleric", "Rog:Rogue", "War:Warrior", "Elf:Elf" })
            Top(game, Body(type.Split(':')[0], type: type.Split(':')[1]));
        var it = kicked ? As(game, "Tajuru Paragon", "{4}{G}") : Play(game, "Tajuru Paragon", "{1}{G}");
        Assert.Equal(("3/2 Green Creature Cleric Elf Rogue Warrior Wizard", kicked ? "Wiz" : "", kicked ? "Deep" : "Elf"), (Looks(game, it), HandOf(game), Topmost(game)));
        if (kicked) Assert.Equal(("Cle,Elf,Rog,War,Wiz", "Bear,Cle,Elf,Rog,War"), (Offer(game), Bottoms(game, 5)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Arthur_Marigold_Knight_brings_a_creature_into_the_attack_for_one_combat(bool together)
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Arthur, Marigold Knight", "{2}{U}{R}{W}");
        Assert.Equal("4/5 Haste", Is(game, it));
        var mine = Mine(game);
        var cards = Deck(game, "Rune:1:Instant Ox:3 Cat:1 Forest Forest Forest Deep:1");
        Declare(game, together ? [it, mine] : [it]);
        if (together)
        {
            var ox = game.State.Object(cards[1]);
            Assert.Equal((Zone.Battlefield, true, true, "Cat,Ox", "Cat,Forest,Forest,Forest,Rune", "Deep"), (ox.Zone, ox.Tapped, ox.Attacking, Offer(game), Bottoms(game, 5), Topmost(game)));
        }
        Strike(game);
        Assert.Equal((together ? Zone.Hand : Zone.Library, together ? 12 : 16), (In(game, cards[1]), Life(game, P1)));
    }

    [Theory]
    [InlineData("Ox", "Battlefield,Library")]
    [InlineData("no", "Library,Library")]
    public void Sunbirds_Invocation_casts_something_as_cheap_from_the_top_cards(string wants, string zones)
    {
        var game = Start();
        Play(game, "Sunbird's Invocation", "{5}{R}");
        var cards = Deck(game, "Ox:3 Hound:4 Forest Deep:1");
        Assert.Equal("Library", Zones(game, cards[0]));
        Say(game, "", wants);
        var it = Spell(game, "{3}", settle: false);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal((zones, Zone.Stack, "Deep"), (Zones(game, cards[0], cards[1]), In(game, it), Topmost(game)));
        Assert.Equal(wants == "Ox" ? "Forest,Hound" : "Forest,Hound,Ox", Bottoms(game, wants == "Ox" ? 2 : 3));
        Settle(game);
        As(game, Grave(game, "Think Twice"), "{2}{U}");
        Assert.Equal("Deep", HandOf(game));
    }

    [Fact]
    public void Sunbirds_Invocation_buries_the_cards_where_none_is_cheap_enough()
    {
        var game = Start();
        Enter(game, "Sunbird's Invocation");
        Deck(game, "Ox:3 Forest Deep:1");
        Spell(game, "{2}");
        Assert.Equal(("Deep", "Forest,Ox"), (Topmost(game), Bottoms(game, 2)));
    }

    [Theory]
    [InlineData("Mine", 5, "5/5", "4/4")]
    [InlineData("Emergent Woodwurm", 7, "2/2", "7/7")]
    public void Emergent_Woodwurm_backs_up_a_creature_which_digs_as_deep_as_its_power_when_it_attacks(string wants, int depth, string mine, string wurm)
    {
        var game = Start(new Do(wants));
        var bear = Mine(game);
        var it = Play(game, "Emergent Woodwurm", "{6}{G}");
        Assert.Equal((mine, wurm), (PT(game, bear), PT(game, it)));
        var cards = Deck(game, string.Join(" ", new[] { "Rune:1:Instant", "Big:8", $"Fit:{depth}:Enchantment" }.Concat(Enumerable.Repeat("Forest", depth - 3))) + " Deep:1");
        Say(game, "", "Fit");
        Declare(game, wants == "Mine" ? bear : it);
        Assert.Equal((Zone.Battlefield, "Deep"), (In(game, cards[2]), Topmost(game)));
        Assert.Equal((depth == 3 ? "" : "Fit,") + string.Join(",", Enumerable.Repeat("Forest", depth - 3)), Offer(game));
        Assert.StartsWith("Big,Forest", Bottoms(game, depth - 1));
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, bear);
        Assert.Equal("Deep", Topmost(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Keldon_Flamesage_casts_a_cheap_instant_or_sorcery_of_the_top_cards_for_nothing(bool yes)
    {
        var game = Start(new Do("Divination"));
        var it = Play(game, "Keldon Flamesage", "{2}{R}");
        Deck(game, "Deep:1");
        var spell = Top(game, "Divination");
        Count(game, it, "+1/+1", 2);
        Deck(game, "Ox:3 Rune:5:Instant Forest");
        Say(game, "without paying", yes ? "yes" : "no");
        Declare(game, it);
        Assert.Equal((yes ? Zone.Graveyard : Zone.Exile, yes ? 2 : 0, yes ? "Forest" : "Deep"), (In(game, spell), Hand(game), Topmost(game)));
        Assert.Equal("Forest,Ox,Rune", Bottoms(game, 3));
    }

    [Fact]
    public void Keldon_Flamesage_enlists_a_creature_that_stays_home()
    {
        var game = Start(new Do("Helper"));
        var it = Enter(game, "Keldon Flamesage");
        var (helper, other) = (Mine(game, 3, name: "Helper"), Mine(game, name: "Other"));
        Declare(game, it);
        Assert.Equal(("5/3", "TU"), (PT(game, it), Turned(game, helper, other)));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData(3, "Ox", "Ox", "Hound")]
    [InlineData(4, "Hound", "Hound", "Deep")]
    [InlineData(0, "Ox", "", "Ox")]
    public void Nessian_Game_Warden_looks_at_a_card_for_each_Forest(int forests, string wants, string hand, string top)
    {
        var game = Start(new Do(wants));
        for (var i = 0; i < forests; i++) Tire(game, Put(game, "Forest"));
        Tire(game, Put(game, "Plains"));
        Put(game, "Forest", P1);
        Deck(game, "Ox:3 Rune:1:Instant Plains Hound:1 Deep:1");
        var it = Play(game, "Nessian Game Warden", "{3}{G}{G}");
        Assert.Equal(("4/5", hand, top), (PT(game, it), HandOf(game), Topmost(game)));
        if (forests == 3) Assert.Equal("Plains,Rune", Bottoms(game, 2));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ignis_Scientia_finds_a_land_and_cooks_what_was_a_creature(bool yes)
    {
        var game = Start(new Do("Island|Dead", yes: yes));
        var cards = Deck(game, "Ox:3 Island Rune:1:Instant Swamp Hound:1 Cat:1 Deep:1");
        var it = Play(game, "Ignis Scientia", "{1}{G}{U}");
        Assert.Equal((yes ? Zone.Battlefield : Zone.Library, yes, "Deep", "2/2"), (In(game, cards[1]), yes && Tapped(game, cards[1]), Topmost(game), PT(game, it)));
        Assert.Equal(yes ? "Cat,Hound,Ox,Rune,Swamp" : "Cat,Hound,Island,Ox,Rune,Swamp", Bottoms(game, yes ? 5 : 6));
        if (yes) Assert.Contains("Island,Swamp", Offers(game));
        var (dead, rune) = (Grave(game, Body("Dead"), P1), Grave(game, Trick()));
        Pay(game, it, "{1}{G}{U}{T}");
        Assert.Equal((Zone.Exile, "Colorless Artifact Food"), (In(game, dead), Made(game)));
        game.Emit(new Untapped(it));
        Say(game, "", "Trick");
        Pay(game, it, "{1}{G}{U}{T}");
        Assert.Equal((Zone.Exile, 1), (In(game, rune), Tokens(game).Count));
    }

    [Fact]
    public void Durnan_sets_a_creature_aside_that_costs_one_less_from_exile()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Durnan of the Yawning Portal", "{3}{G}");
        Assert.Equal("3/3", PT(game, it));
        var cards = Deck(game, "Rune:1:Instant Ox:3 Cat:1 Forest Deep:1");
        Declare(game, it);
        Assert.Equal((Zone.Exile, "Cat,Forest,Rune", "Deep"), (In(game, cards[1]), Bottoms(game, 3), Topmost(game)));
        Assert.Contains("Cat,Ox", Offers(game));
        game.Emit(new CombatEnded());
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, cards[1], "{1}"));
        As(game, cards[1], "{2}");
        Assert.Equal(Zone.Battlefield, In(game, cards[1]));
    }

    [Theory]
    [InlineData("Ox", "Battlefield,Library")]
    [InlineData("no", "Library,Library")]
    public void Cosmic_Cube_casts_a_spell_as_cheap_as_your_strongest_attacker_is_strong(string wants, string zones)
    {
        var game = Start();
        var it = Play(game, "Cosmic Cube", "{5}");
        var (small, big) = (Mine(game, 1), Mine(game, 3));
        Mine(game, 9, name: "Idle");
        var cards = Deck(game, "Ox:3 Hound:4 Forest Forest Forest Forest Deep:1");
        Say(game, "", wants);
        Declare(game, small, big);
        Assert.Equal((zones, "Deep"), (Zones(game, cards[0], cards[1]), Topmost(game)));
        Assert.Equal(wants == "Ox" ? "Forest,Forest,Forest,Forest,Hound" : "Forest,Forest,Forest,Forest,Hound,Ox", Bottoms(game, wants == "Ox" ? 5 : 6));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Hound"));
        game.Emit(new CombatEnded());
        Say(game, "", "Cosmic Cube", P1);
        As(game, Held(game, "Disenchant", P1), "{2}{W}", by: P1, left: 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Held(game, "Disenchant", P1), "{3}{W}", by: P1, left: 2);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false, "{1}{U}", "Rune")]
    [InlineData(true, "{5}{U}", "Charm,Rune")]
    public void Thundertrap_Trainer_and_its_offspring_each_find_a_noncreature_nonland_card(bool young, string mana, string hand)
    {
        var game = Start(new Do("Ox|Forest|Rune|Charm"));
        Deck(game, "Ox:3 Rune:1:Instant Forest Hound:1 Charm:2:Enchantment Cat:1 Cat:1 Cat:1 Deep:1");
        if (!young) Say(game, "offspring", "no");
        var it = As(game, "Thundertrap Trainer", mana);
        Assert.Equal(("1/2", hand), (PT(game, it), HandOf(game)));
        Assert.Equal(young ? "1/1 Blue Creature Otter Wizard" : "", Made(game));
        Assert.Equal(young ? "Deep" : "Charm", Topmost(game));
        Assert.Equal("Forest,Hound,Ox", young ? Bottoms(game, 6).Replace("Cat,", "") : Bottoms(game, 3));
    }

    [Fact]
    public void Carth_finds_a_planeswalker_as_he_enters_or_one_of_yours_dies_and_makes_loyalty_abilities_cost_one_more()
    {
        var game = Start(new Do("Jace Beleren"));
        Deck(game, "Forest Forest Forest Forest Forest Forest");
        var first = Top(game, "Jace Beleren");
        var it = Play(game, "Carth the Lion", "{2}{B}{G}");
        Assert.Equal(("3/5", "Jace Beleren"), (PT(game, it), HandOf(game)));
        var jace = As(game, first, "{1}{U}{U}");
        Assert.Equal(3, Counters(game, jace, "loyalty"));
        Use(game, jace, "each player draws");
        Assert.Equal(6, Counters(game, jace, "loyalty"));
        Turn(game, P0);
        Use(game, jace, "target player draws");
        Assert.Equal(6, Counters(game, jace, "loyalty"));
        var theirs = Put(game, "Jace Beleren", P1);
        Settle(game);
        Turn(game, P1);
        Use(game, theirs, "each player draws", P1);
        Assert.Equal(5, Counters(game, theirs, "loyalty"));
        Top(game, "Garruk Wildspeaker");
        Say(game, "", "Garruk Wildspeaker");
        Dies(game, theirs);
        Assert.DoesNotContain("Garruk", HandOf(game));
        Dies(game, jace);
        Assert.Contains("Garruk", HandOf(game));
    }

    [Fact]
    public void Case_File_Auditor_digs_for_an_enchantment_as_it_enters_and_as_you_solve_a_case()
    {
        var game = Start(new Do("Charm|Glow"));
        Deck(game, "Ox:3 Charm:2:Enchantment Forest Forest Forest Forest Glow:3:Enchantment+Artifact Cat:1 Cat:1 Cat:1 Cat:1 Cat:1 Deep:1");
        var it = Play(game, "Case File Auditor", "{2}{W}");
        Assert.Equal(("1/4", "Charm", "Forest,Forest,Forest,Forest,Ox", "Glow"), (PT(game, it), HandOf(game), Bottoms(game, 5), Topmost(game)));
        Assert.False(For(game, Held(game, Charm() with { ManaCost = ManaCost.Parse("{U}") }), "{R}"));
        As(game, "Case of the Filched Falcon", "{R}");
        Turn(game, P0, Step.End);
        Assert.Equal("Glow", Topmost(game));
        Stone(game);
        Stone(game);
        Turn(game, P0, Step.End);
        Assert.Contains("Glow", HandOf(game));
        Assert.Equal("Deep", Topmost(game));
        Turn(game, P0, Step.End);
        Assert.Equal("Deep", Topmost(game));
    }

    [Theory]
    [InlineData("Wolf", "Werewolf", "U")]
    [InlineData("Ox", "Ox", "T")]
    public void Howlpack_Piper_plays_a_creature_from_hand_and_untaps_for_a_Wolf(string name, string type, string turned)
    {
        var game = Start(new Do(name), new Do("Howlpack Piper // Wildsong Howler"));
        var it = As(game, "Howlpack Piper // Wildsong Howler", "{3}{G}", settle: false);
        Assert.Equal("day", game.State.DayNight ?? "day", ignoreCase: true);
        As(game, "Counterspell", "{U}{U}", by: P1, settle: false);
        Settle(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("2/2 Green Creature Human Werewolf", Looks(game, it));
        var held = Held(game, Body(name, type: type));
        Held(game, Trick());
        OnlyAsASorcery(game, it, "{1}{G}{T}");
        Pay(game, it, "{1}{G}", settle: false);
        Assert.True(Tapped(game, it));
        Settle(game);
        Assert.Equal((Zone.Battlefield, turned), (In(game, held), Turned(game, it)));
    }

    [Fact]
    public void Wildsong_Howler_digs_as_it_enters_and_as_night_falls()
    {
        var game = Start(new Do("Ox|Cat"));
        var it = Cast(game, "Howlpack Piper // Wildsong Howler");
        Deck(game, "Ox:3 Rune:1:Instant Forest Forest Forest Forest Cat:1 Deep:1");
        Dawn(game, P1);
        Assert.Equal("Ox", Topmost(game));
        Dawn(game, P0);
        Assert.Equal(("4/4 Green Creature Werewolf", "Ox", "Forest,Forest,Forest,Forest,Rune", "Cat"), (Looks(game, it), HandOf(game), Bottoms(game, 5), Topmost(game)));
        Cast(game, "Howlpack Piper // Wildsong Howler");
        Assert.Equal("Cat,Ox", HandOf(game));
        Spell(game, "{1}");
        Dawn(game, P1);
        Assert.Equal("2/2", PT(game, it));
    }

    [Fact]
    public void Invasion_of_Ravnica_exiles_what_is_not_two_colors_and_its_Paragon_digs_for_what_is()
    {
        var game = Start(new Do("Three"));
        var (three, two, one) = (Foe(game, name: "Three", cost: "{W}{U}{B}"), Foe(game, name: "Two", cost: "{W}{U}"), Foe(game, name: "One", cost: "{W}"));
        Put(game, "Plains", P1);
        Stone(game, P1);
        Mine(game, cost: "{W}");
        var it = Play(game, "Invasion of Ravnica // Guildpact Paragon", "{5}");
        Assert.Equal(("Exile,Battlefield,Battlefield", "One,Stone,Three", 4), (Zones(game, three, two, one), Offer(game), Counters(game, it, "defense")));
        Defeat(game, it);
        Assert.Equal("5/5 Colorless Artifact Creature Construct", Looks(game, it));
        Deck(game, "Ox:3 Forest Forest Forest Deep:1");
        Top(game, Trick("{2}{R}{G}", name: "Pair"));
        Top(game, Trick("{W}{U}{B}", name: "Trio"));
        Spell(game, "{W}");
        Spell(game, "{W}{U}{B}");
        Assert.Equal("Trio", Topmost(game));
        Say(game, "", "Pair");
        Spell(game, "{W}{B}");
        Assert.Equal(("Pair", "Forest,Forest,Forest,Ox,Trio", "Deep"), (HandOf(game), Bottoms(game, 5), Topmost(game)));
    }

    [Fact]
    public void Definitely_Not_a_Turtle_leaves_a_land_or_a_legendary_Turtle()
    {
        var game = Start(new Do("Leo"));
        foreach (var card in new[] { Body("Deep"), Body("Shell", type: "Turtle"), Legend("King", "{1}"), Legend("Leo", "{1}", type: "Turtle"), Body("Ox"), Trick() }) Top(game, card);
        Top(game, "Island");
        var it = Play(game, "Definitely Not a Turtle", "{3}");
        Assert.Equal("3/2", PT(game, it));
        Dies(game, it);
        Assert.Equal(("Leo", "Island,Leo", "Island,King,Ox,Shell,Trick", "Deep"), (HandOf(game), Offer(game), Bottoms(game, 5), Topmost(game)));
    }

    [Fact]
    public void Conjurers_Mantle_digs_for_a_card_of_the_bearers_type()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Conjurer's Mantle", "{1}{W}");
        var (mine, other) = (Mine(game, type: "Goblin Wizard"), Mine(game, name: "Other"));
        Pay(game, it, "{1}");
        Assert.Equal("3/3 Vigilance", Is(game, mine));
        Deck(game, "Ox:3 Forest Forest Deep:1");
        Top(game, Body("Wiz", type: "Human Wizard"));
        Top(game, Trick() with { Name = "Kin", Types = ["Kindred", "Instant"], Subtypes = ["Goblin"] });
        Top(game, Body("Man", type: "Human"));
        Say(game, "", "Wiz");
        Declare(game, other);
        Assert.Equal("Man", Topmost(game));
        game.Emit(new CombatEnded());
        Declare(game, mine);
        Assert.Equal(("Wiz", "Kin,Wiz", "Forest,Forest,Kin,Man,Ox", "Deep"), (HandOf(game), Offer(game), Bottoms(game, 5), Topmost(game)));
    }

    [Fact]
    public void Paradox_Surveyor_finds_a_land_or_a_card_with_X()
    {
        var game = Start(new Do("Blaze"));
        Deck(game, "Ox:3 Rune:1:Instant Cat:2");
        Top(game, "Blaze");
        Top(game, "Island");
        var it = As(game, "Paradox Surveyor", "{G}{U}{U}");
        Assert.Equal(("3/3 Reach", "Blaze", "Blaze,Island", "Cat,Island,Ox,Rune"), (Is(game, it), HandOf(game), Offer(game), Bottoms(game, 4)));
        Assert.True(For(game, Held(game, "Paradox Surveyor"), "{G}{G}{U}"));
        Assert.False(For(game, Held(game, "Paradox Surveyor"), "{G}{R}{U}"));
    }

    [Theory]
    [InlineData("player", "Garruk Wildspeaker")]
    [InlineData("planeswalker", "Ox")]
    [InlineData("creature", "")]
    public void Garruks_Harbinger_looks_as_deep_as_the_damage_it_deals(string to, string hand)
    {
        var game = Start(new Do(hand), new Do("Garruk's Harbinger"));
        var it = Play(game, "Garruk's Harbinger", "{1}{G}{G}");
        Assert.Equal("4/3", PT(game, it));
        Deck(game, "Ox:3 Rune:1:Instant");
        Top(game, "Garruk Wildspeaker");
        Top(game, "Jace Beleren");
        if (to == "player") Fight(game, [it]);
        else
        {
            game.DealDamage(it, TargetRef.Of(to == "creature" ? Foe(game, 1, 9) : Put(game, "Jace Beleren", P1)), 4, true);
            Settle(game);
        }
        Assert.Equal(hand, HandOf(game));
        if (hand != "") Assert.Equal("Garruk Wildspeaker,Ox", Offer(game));
        var mine = Mine(game);
        Say(game, "", "Garruk's Harbinger|Mine", P1);
        Cast(game, "Murder", P1);
        Assert.Equal("Battlefield,Graveyard", Zones(game, it, mine));
        Cast(game, "Lightning Bolt", P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Jodah_strengthens_legends_by_their_number_and_casts_a_cheaper_one_for_a_legend_from_hand()
    {
        var game = Start();
        var (king, mine, foe) = (Put(game, Legend("King", "{4}"), P0), Mine(game), Put(game, Legend("Foe", "{1}"), P1));
        var it = Play(game, "Jodah, the Unifier", "{W}{U}{B}{R}{G}");
        Assert.Equal(("7/7", "4/4", "2/2", "2/2"), (PT(game, it), PT(game, king), PT(game, mine), PT(game, foe)));
        foreach (var card in new[] { Body("Deep"), Legend("Prince", "{2}"), Legend("Duke", "{3}"), Trick("{1}"), Body("Ox", cost: "{1}") }) Top(game, card);
        Top(game, Thing("Castle", "", "Land") with { Supertypes = ["Legendary"] });
        Spell(game, "{1}", "Artifact");
        Assert.Equal("Castle", Topmost(game));
        var queen = As(game, Legend("Queen", "{3}"), "{3}", settle: false);
        game.CheckStateAndTriggers();
        while (game.State.Stack.Count > 1) ResolveTop(game);
        Assert.Equal((1, Zone.Stack, "Deep", "Castle,Duke,Ox,Trick"), (On(game, "Prince"), In(game, queen), Topmost(game), Bottoms(game, 4)));
        Settle(game);
        Assert.Equal("9/9", PT(game, it));
    }

    [Fact]
    public void Jodah_leaves_a_legend_you_do_not_cast_in_exile_and_ignores_legends_from_elsewhere()
    {
        var game = Start(new Do(no: "without paying"));
        Enter(game, "Jodah, the Unifier");
        Top(game, Legend("Prince", "{2}"));
        Top(game, Trick());
        As(game, Legend("Queen", "{3}"), "{3}");
        Assert.Equal(("Prince", "Trick"), (ExileOf(game), Bottoms(game, 1)));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield, "Big,Forest")]
    [InlineData(false, Zone.Library, "Big,Forest,Ox")]
    public void Treasure_Keeper_leaves_a_cheap_card_to_cast_for_nothing(bool yes, Zone zone, string rest)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Treasure Keeper", "{4}");
        Assert.Equal("3/3", PT(game, it));
        var cards = Deck(game, "Forest Big:4 Ox:3 Deep:1");
        Dies(game, it);
        Assert.Equal((zone, rest, "Deep"), (In(game, cards[2]), Bottoms(game, yes ? 2 : 3), Topmost(game)));
    }

    [Fact]
    public void Amplifire_takes_twice_the_size_of_the_next_creature_until_your_next_turn()
    {
        var game = Start();
        var it = Play(game, "Amplifire", "{2}{R}{R}");
        Assert.Equal("1/1", PT(game, it));
        Count(game, it, "+1/+1", 1);
        Top(game, Body("Deep"));
        Top(game, Body("Ox", 3, 1));
        Top(game, "Forest");
        Top(game, Trick());
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("2/2", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("7/3", "Deep", "Forest,Ox,Trick"), (PT(game, it), Topmost(game), Bottoms(game, 3)));
        Turn(game, P1);
        Assert.Equal("7/3", PT(game, it));
        Turn(game, P0);
        Assert.Equal("2/2", PT(game, it));
        game.MoveToZone(game.Find("Ox").Id, Zone.Exile);
        game.MoveToZone(game.Find("Deep").Id, Zone.Exile);
        Go(game, Step.Upkeep);
        Assert.Equal("1/1", PT(game, it));
    }

    [Fact]
    public void Coalstoke_Gearhulk_borrows_a_creature_from_any_graveyard_until_your_end_step()
    {
        var game = Start(new Do("Dead"));
        var dead = Grave(game, Body("Dead", 3, 3, cost: "{4}"), P1);
        Grave(game, Body("Big", cost: "{5}"));
        Grave(game, Trick());
        Grave(game, Body("Small"));
        var it = Play(game, "Coalstoke Gearhulk", "{1}{B}{B}{R}{R}");
        Assert.Equal(("5/4 Deathtouch,Menace", "3/3 Deathtouch,Haste,Menace", P0, 1, "Dead,Small"), (Is(game, it), Is(game, dead), Whose(game, dead), Counters(game, dead, "finality"), Offer(game)));
        Turn(game, P1, Step.End);
        Assert.Equal(("3/3 Deathtouch,Haste,Menace", Zone.Battlefield), (Is(game, dead), In(game, dead)));
        Turn(game, P0, Step.End);
        Assert.Equal("Exile,Battlefield", Zones(game, dead, it));
    }

    [Fact]
    public void Coalstoke_Gearhulks_loan_is_exiled_when_it_dies()
    {
        var game = Start();
        var dead = Grave(game, Body("Dead"));
        Enter(game, "Coalstoke Gearhulk");
        Dies(game, dead);
        Assert.Equal(Zone.Exile, In(game, dead));
    }

    [Fact]
    public void Kami_of_Industry_lends_a_cheap_artifact_with_haste_for_the_turn()
    {
        var game = Start(new Do("Golem"));
        var dead = Grave(game, Golem(cost: "{3}"));
        Grave(game, Golem("Big", cost: "{4}"));
        Grave(game, Golem("Theirs"), P1);
        Grave(game, Body("Ox"));
        Grave(game, Golem("Other", cost: "{1}"));
        var it = Play(game, "Kami of Industry", "{4}{R}");
        Assert.Equal(("3/6", Zone.Battlefield, "2/2 Haste", "Golem,Other"), (PT(game, it), In(game, dead), Is(game, dead), Offer(game)));
        Go(game, Step.End);
        Assert.Equal("Graveyard,Battlefield", Zones(game, dead, it));
    }

    static void Unlock(Game game, ObjectId room, string mana, bool back)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room && x.Back == back);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less));
        Assert.True(Open(mana));
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().First(x => x.Room == room && x.Back == back), P0);
        Settle(game);
    }

    [Fact]
    public void Polluted_Cistern_drains_for_each_type_milled_and_Dim_Oubliette_raises_a_creature()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Polluted Cistern // Dim Oubliette", "{1}{B}");
        var cards = Deck(game, "Ox:3 Rune:1:Instant Golem:2:Artifact+Creature Deep:1");
        Grave(game, Trick(name: "Discarded"));
        Settle(game);
        Assert.Equal("20:20", Lives(game));
        Unlock(game, it, "{4}{B}", true);
        Assert.Equal(("20:17", "Battlefield,Graveyard,Graveyard", "Deep", "Golem,Ox"), (Lives(game), Zones(game, cards[..3]), Topmost(game), Offer(game)));
        foreach (var id in game.P1().Library.Take(2).ToList()) game.MoveToZone(id, Zone.Graveyard);
        Settle(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Fact]
    public void Dim_Oubliette_cast_by_itself_opens_its_door()
    {
        var game = Start();
        var cards = Deck(game, "Forest Ox:3 Forest");
        var room = Back(game, "Polluted Cistern // Dim Oubliette", "{4}{B}");
        Assert.Equal(("Graveyard,Battlefield,Graveyard", "20:20", Zone.Battlefield), (Zones(game, cards), Lives(game), In(game, room)));
    }

    [Theory]
    [InlineData("Ox", "Ox")]
    [InlineData("Sky Skiff", "Sky Skiff")]
    public void Carrion_Cruiser_mills_two_and_returns_a_creature_or_vehicle(string wants, string hand)
    {
        var game = Start(new Do(wants));
        Deck(game, "Ox:3 Stone:1:Artifact Deep:1");
        Grave(game, "Sky Skiff");
        var it = Play(game, "Carrion Cruiser", "{2}{B}");
        Assert.Equal((hand, "Ox,Sky Skiff", "Deep", false), (HandOf(game), Offer(game), Topmost(game), Now(game, it).IsCreature));
        var crew = Mine(game, 1);
        Pay(game, it, "", "crew");
        Assert.Equal(("3/2", true), (PT(game, it), Tapped(game, crew)));
    }

    [Fact]
    public void Atraxa_Grand_Unifier_takes_a_card_of_each_type_from_ten()
    {
        var game = Start(new Do("Golem|Hound"));
        Deck(game, "Golem:2:Artifact+Creature Stone:1:Artifact Ox:3 Hound:1 Charm:2:Enchantment Rune:1:Instant Rite:1:Sorcery Siege:3:Battle Jace:3:Planeswalker Forest Deep:1");
        var it = Play(game, "Atraxa, Grand Unifier", "{3}{G}{W}{U}{B}");
        Assert.Equal("7/7 Deathtouch,Flying,Lifelink,Vigilance", Is(game, it));
        Assert.Equal(("Charm,Forest,Golem,Hound,Jace,Rite,Rune,Siege", "Ox,Stone", "Deep"), (HandOf(game), Bottoms(game, 2), Topmost(game)));
    }

    [Fact]
    public void Atraxa_Grand_Unifier_need_not_take_any_of_a_type()
    {
        var game = Start(new Do(few: true, yes: false));
        Deck(game, "Ox:3 Rune:1:Instant Forest");
        Enter(game, "Atraxa, Grand Unifier");
        Assert.Equal((0, 43), (Hand(game), Library(game)));
        Assert.Contains("Ox", Bottoms(game, 10));
    }

    [Fact]
    public void Foreboding_Steamboat_holds_two_creatures_of_each_player_and_turns_them_into_clues()
    {
        var game = Start(new Do("A|B|Helper"), new Do("X|Y"));
        var (a, b, c) = (Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C"));
        var (x, y, z) = (Foe(game, name: "X"), Foe(game, name: "Y"), Foe(game, name: "Z"));
        var token = Token(game, P1);
        var it = Play(game, "Foreboding Steamboat", "{3}{B}{B}");
        Assert.Equal(("Exile,Exile,Battlefield", "Exile,Exile,Battlefield", Zone.Battlefield), (Zones(game, a, b, c), Zones(game, x, y, z), In(game, token)));
        Pay(game, it, "", "crew");
        Assert.Equal("5/7", PT(game, it));
        Say(game, "", "X");
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, P1, "Colorless Artifact Clue"), (In(game, x), game.State.Object(x).Owner, Made(game)));
        game.Emit(new CombatEnded());
        Dies(game, it);
        Assert.Equal("Battlefield,Battlefield,Graveyard,Battlefield", Zones(game, a, b, x, y));
        Assert.Equal(P1, Whose(game, y));
    }

    [Fact]
    public void Foreboding_Steamboat_with_nothing_in_its_hold_finds_no_clue()
    {
        var game = Start();
        var it = Enter(game, "Foreboding Steamboat");
        Mine(game);
        Pay(game, it, "", "crew");
        Declare(game, it);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void The_Kami_War_exiles_returns_and_becomes_O_Kagachi()
    {
        var game = Start(new Do("Foe|Second"), new Do("Junk|Ox"));
        var (foe, second, land) = (Foe(game), Foe(game, name: "Second"), Put(game, "Plains", P1));
        var mine = Mine(game);
        for (var i = 0; i < 2; i++) Junk(game, P1);
        Junk(game);
        var it = Play(game, "The Kami War // O-Kagachi Made Manifest", "{1}{W}{U}{B}{R}{G}");
        Assert.Equal(("Exile,Battlefield,Battlefield,Battlefield", "Foe,Second"), (Zones(game, foe, second, mine, land), Offer(game)));
        Turn(game, P0, Step.Main1);
        Assert.Equal((Zone.Hand, "Mine,Second", 2, 1, 1), (In(game, second), Offer(game), Hand(game, P1), game.P1().Graveyard.Count, Hand(game)));
        Turn(game, P0, Step.Main1);
        Assert.Equal(("6/6 White Blue Black Red Green Creature Enchantment Dragon Spirit", "6/6 Flying,Trample", Zone.Exile, 0), (Looks(game, it), Is(game, it), In(game, foe), Counters(game, it, "lore")));
        foreach (var id in game.P0().Graveyard.ToList()) game.MoveToZone(id, Zone.Exile);
        var (ox, cat) = (Grave(game, Body("Ox", cost: "{3}{G}")), Grave(game, Body("Cat", cost: "{G}")));
        Grave(game, "Forest");
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal(("Hand,Graveyard", "10/6", "Cat,Ox"), (Zones(game, ox, cat), PT(game, it), Offer(game, who: P1)));
        Turn(game, P1);
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData("Ox", "Hand,Graveyard")]
    [InlineData("none", "Graveyard,Graveyard")]
    public void Samwise_saves_what_died_this_turn_and_the_Ring_tempts_you(string wants, string zones)
    {
        var game = Start(new Do("Samwise the Stouthearted"));
        var old = Mine(game, name: "Old");
        Dies(game, old);
        Turn(game, P1);
        var (ox, second) = (Mine(game, name: "Ox"), Mine(game, name: "Second"));
        Dies(game, ox);
        Dies(game, second);
        Dies(game, Foe(game));
        Grave(game, Body("Milled"));
        Say(game, "target", wants);
        var it = Play(game, "Samwise the Stouthearted", "{1}{W}");
        Assert.Equal(("2/1", zones, "Ox,Second"), (PT(game, it), Zones(game, ox, second), Offers(game)[0]));
        Assert.Equal((1, it, true), (game.P0().RingTempted, game.P0().RingBearer, Now(game, it).Supertypes.Contains("Legendary")));
    }

    [Fact]
    public void Augury_Adept_gives_the_top_card_and_its_value_in_life()
    {
        var game = Start();
        var it = Play(game, "Augury Adept", "{1}{W}{U}");
        Deck(game, "Ox:5 Forest");
        Fight(game, [it]);
        Assert.Equal(("Ox", "25:18"), (HandOf(game), Lives(game)));
        Hit(game, it, P1, 2, false);
        Assert.Equal("Ox", HandOf(game));
        Hit(game, it, P1, 2);
        Assert.Equal(("Forest,Ox", "25:14"), (HandOf(game), Lives(game)));
    }

    [Fact]
    public void Yuriko_comes_by_ninjutsu_and_each_Ninja_that_hits_costs_the_opponent_the_top_cards_value()
    {
        var game = Start(new Do("Mine"));
        var (mine, ninja, other) = (Mine(game), Mine(game, 1, name: "Nin", type: "Ninja"), Mine(game, 1, name: "Other"));
        var it = Held(game, "Yuriko, the Tiger's Shadow");
        Deck(game, "Ox:5 Cat:2 Deep:9");
        Declare(game, mine, ninja, other);
        Blocks(game);
        Pay(game, it, "{U}{B}", "ninjutsu");
        Assert.Equal((Zone.Hand, true, true), (In(game, mine), Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal(("Cat,Mine,Ox", "20:10", "Deep"), (HandOf(game), Lives(game), Topmost(game)));
        Begin(game, Step.Main2);
        Assert.Equal("1/3", PT(game, Play(game, "Yuriko, the Tiger's Shadow", "{1}{U}{B}")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Soulherder_flickers_another_creature_of_yours_at_your_end_step(bool yes)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Play(game, "Soulherder", "{1}{W}{U}");
        var ox = Put(game, Body("Ox"), P1);
        game.Emit(new ControlChanged(ox, P0));
        Count(game, ox, "+1/+1", 2);
        Foe(game);
        Turn(game, P1, Step.End);
        Assert.Equal(2, Counters(game, ox));
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Battlefield, yes ? 0 : 2, yes ? P1 : P0, yes ? "2/2" : "1/1"), (In(game, ox), Counters(game, ox), Whose(game, ox), PT(game, it)));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Soulherder") || x.Contains("Foe"));
        game.MoveToZone(game.Find("Foe").Id, Zone.Exile);
        Settle(game);
        Assert.Equal(yes ? "3/3" : "2/2", PT(game, it));
    }

    [Fact]
    public void Valkyries_Call_brings_your_dead_back_as_Angels_once()
    {
        var game = Start();
        Play(game, "Valkyrie's Call", "{3}{W}{W}");
        var (mine, token, angel, foe) = (Mine(game), Token(game), Mine(game, name: "Seraph", type: "Angel"), Foe(game));
        var theirs = Put(game, Body("Lent"), P1);
        game.Emit(new ControlChanged(theirs, P0));
        foreach (var id in new[] { mine, token, angel, foe, theirs }) Dies(game, id);
        Assert.Equal(("Battlefield,Graveyard,Graveyard,Battlefield", "3/3 Green Creature Angel Bear", "3/3 Flying"), (Zones(game, mine, angel, foe, theirs), Looks(game, mine), Is(game, mine)));
        Assert.Equal((P1, 1), (Whose(game, theirs), Counters(game, mine)));
        Dies(game, mine);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Fact]
    public void Captain_Nghathrod_mills_for_Horrors_and_takes_what_they_milled()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Captain N'ghathrod", "{3}{U}{B}");
        var (horror, mine) = (Mine(game, 2, name: "Hor", type: "Horror"), Mine(game));
        Assert.Equal(("3/6 Menace", "2/2 Menace", "2/2"), (Is(game, it), Is(game, horror), Is(game, mine)));
        Deck(game, "Ox:3 Rune:1:Instant Stone:1:Artifact", P1);
        Grave(game, Body("Old"), P1);
        Fight(game, [horror, mine]);
        Assert.Equal(("20:16", 3, "Stone"), (Lives(game), game.P1().Graveyard.Count, Topmost(game, P1)));
        Fight(game, [it]);
        Assert.Equal((6, 20), (game.P1().Graveyard.Count, Life(game)));
        Go(game, Step.End);
        Assert.Equal(("Ox,Stone", P0, 1), (Offer(game), Whose(game, game.Find("Ox").Id), On(game, "Ox")));
        Turn(game, P1);
        Turn(game, P0, Step.End);
        Assert.Equal(0, On(game, "Stone"));
    }

    [Theory]
    [InlineData("Forest", "Plains", 2)]
    [InlineData("Junk", "Plains", 1)]
    [InlineData("Junk", "Tok", 0)]
    public void Eumidian_Wastewaker_has_both_give_up_a_card_or_permanent_and_draws_for_lands(string mine, string theirs, int drawn)
    {
        var game = Start(new Do(mine), new Do(theirs));
        var it = Play(game, "Eumidian Wastewaker", "{2}{B}{B}");
        Assert.Equal("4/4", PT(game, it));
        Junk(game);
        Put(game, "Forest");
        Held(game, "Plains", P1);
        Put(game, Thing("Tok", "", "Land") with { IsToken = true }, P1);
        Say(game, "Choose one", mine == "Junk" ? "Discard" : "Sacrifice");
        Say(game, "Choose one", theirs == "Plains" ? "Discard" : "Sacrifice", P1);
        Declare(game, it);
        Assert.Equal(drawn, int.Parse(Flow(game).Split('-')[0]));
        Assert.Equal((mine == "Forest" ? 0 : 1, mine == "Junk" ? 0 : 1, theirs == "Plains" ? 0 : 1, theirs == "Tok" ? 0 : 1),
            (On(game, "Forest"), HandOf(game).Contains("Junk") ? 1 : 0, Hand(game, P1), On(game, "Tok", P1)));
    }

    [Fact]
    public void Eumidian_Wastewakers_encore_sends_a_hasty_copy_for_a_turn()
    {
        var game = Start();
        var it = Grave(game, "Eumidian Wastewaker");
        OnlyAsASorcery(game, it, "{6}{B}{B}", "encore");
        Pay(game, it, "{6}{B}{B}", "encore");
        Assert.Equal((Zone.Exile, "4/4 Black Creature Cleric Insect", true), (In(game, it), Made(game), Has(game, Tokens(game)[0].Id, "Haste")));
        Junk(game);
        Assert.Equal("Eumidian Wastewaker", Declare(game));
        game.Emit(new CombatEnded());
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Illuna_mutates_and_finds_a_nonland_permanent_for_battlefield_or_hand(bool field)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, type: "Beast");
        Mine(game, name: "Man", type: "Human");
        var cards = Deck(game, "Forest Rune:1:Instant Ox:3 Deep:1");
        Say(game, "onto the battlefield", field ? "yes" : "no");
        Say(game, "Choose one", field ? "battlefield" : "hand");
        var it = Way(game, "Illuna, Apex of Wishes", "{3}{G}{U}{U}", "with mutate");
        Assert.Equal(("6/6 Flying,Trample", "Exile,Exile", field ? Zone.Battlefield : Zone.Hand, "Deep"), (Is(game, mine), Zones(game, cards[..2]), In(game, cards[2]), Topmost(game)));
        Assert.NotEqual(Zone.Hand, In(game, it));
        Assert.Equal("6/6", PT(game, Play(game, "Illuna, Apex of Wishes", "{2}{G}{U}{R}")));
        Assert.Equal("Deep", Topmost(game));
    }

    [Theory]
    [InlineData("{4}{B}{B}", "Battlefield,Graveyard")]
    [InlineData("{4}{U}{U}", "Hand,Hand")]
    [InlineData("{4}{U}{B}", "Battlefield,Hand")]
    [InlineData("{2}{B}{B}{U}{U}", "Hand,Graveyard")]
    public void Deceit_does_what_the_mana_spent_on_it_says(string mana, string zones)
    {
        var game = Start(new Do("Rune|Foe"));
        var (foe, rune) = (Foe(game), Held(game, Trick(name: "Rune"), P1));
        Held(game, "Plains", P1);
        var it = As(game, "Deceit", mana);
        Assert.Equal((zones, Zone.Battlefield, "5/5"), (Zones(game, foe, rune), In(game, it), PT(game, it)));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Plains") || x.Contains("Deceit"));
    }

    [Fact]
    public void Deceit_evoked_does_its_deed_and_goes()
    {
        var game = Start(new Do("Rune"));
        var rune = Held(game, Trick(name: "Rune"), P1);
        var it = Way(game, "Deceit", "{B}{B}", "with evoke");
        Assert.Equal("Graveyard,Graveyard", Zones(game, it, rune));
    }

    [Fact]
    public void Null_Summoner_exiles_a_card_from_a_hand_that_threshold_lets_you_cast_with_any_mana()
    {
        var game = Start(new Do("Ox"));
        var ox = Held(game, Body("Ox", 3, 3, cost: "{W}{W}"), P1);
        Held(game, "Plains", P1);
        Junk(game, P1);
        Put(game, "Null Summoner");
        Settle(game);
        Assert.Equal(3, Hand(game, P1));
        var it = Play(game, "Null Summoner", "{2}{U}{B}");
        Assert.Equal(("4/2", Zone.Exile, "Junk,Ox", 2), (PT(game, it), In(game, ox), Offer(game), Hand(game, P1)));
        for (var i = 0; i < 6; i++) Grave(game, Trick());
        Assert.False(For(game, ox, "{R}{R}"));
        Grave(game, Trick());
        Assert.False(For(game, ox, "{R}"));
        Assert.False(For(game, ox, "{W}{W}", by: P1));
        As(game, ox, "{R}{R}");
        Assert.Equal((Zone.Battlefield, P0), (In(game, ox), Whose(game, ox)));
    }

    [Fact]
    public void Shimian_Specter_exiles_every_card_of_a_name_from_graveyard_hand_and_library()
    {
        var game = Start(new Do("Rune"));
        ObjectId Rune(Zone zone, PlayerId who) => Put(game, Trick(name: "Rune"), who, zone);
        ObjectId[] theirs = [Rune(Zone.Hand, P1), Rune(Zone.Hand, P1), Rune(Zone.Graveyard, P1), Rune(Zone.Library, P1)];
        var (mine, other) = (Rune(Zone.Hand, P0), Junk(game, P1));
        Held(game, "Plains", P1);
        var it = Play(game, "Shimian Specter", "{2}{B}{B}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Fight(game, [it]);
        Assert.Equal(("Exile,Exile,Exile,Exile", "Hand,Hand", true), (Zones(game, theirs), Zones(game, mine, other), Shuffled(game, P1)));
        Assert.Contains("Junk,Rune,Rune", Offers(game));
    }

    [Fact]
    public void Visage_of_Dread_takes_an_artifact_or_creature_from_a_hand_and_is_crafted_with_two_creatures()
    {
        var game = Start(new Do("Ox|A|Dead"));
        var ox = Held(game, Body("Ox"), P1);
        Held(game, Thing("Stone", "{1}", "Artifact"), P1);
        Junk(game, P1);
        var it = Play(game, "Visage of Dread // Dread Osseosaur", "{1}{B}");
        Assert.Equal((Zone.Graveyard, "Ox,Stone", 2), (In(game, ox), Offer(game), Hand(game, P1)));
        var a = Mine(game, name: "A");
        Assert.False(Offered(game, it, "{5}{B}", "craft"));
        var dead = Grave(game, Body("Dead"));
        Deck(game, "Forest Forest Ox:3 Cat:1 Deep:1");
        OnlyAsASorcery(game, it, "{5}{B}", "craft");
        Pay(game, it, "{5}{B}", "craft");
        Assert.Equal(("Exile,Exile", "5/4 Black Creature Dinosaur Horror Skeleton", "5/4 Menace", "Ox"), (Zones(game, a, dead), Looks(game, it), Is(game, it), Topmost(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal("Deep", Topmost(game));
        game.Emit(new CombatEnded());
        Say(game, "mill", "no");
        Declare(game, it);
        Assert.Equal("Deep", Topmost(game));
    }

    [Fact]
    public void Calamity_copies_those_that_saddled_it_into_the_attack()
    {
        var game = Start(new Do("Rider|Groom"));
        var it = Play(game, "Calamity, Galloping Inferno", "{4}{R}{R}");
        Assert.Equal("4/6 Haste", Is(game, it));
        var beaver = Put(game, "Giant Beaver");
        var (rider, _, king, groom) = (Mine(game, 1, name: "Rider"), Mine(game, name: "Idle"), Put(game, Legend("King", "{1}", 1), P0), Mine(game, 9, name: "Groom"));
        Say(game, "saddle", "Groom");
        Pay(game, beaver, "", "saddle");
        Assert.True(Tapped(game, groom));
        Say(game, "saddle", "Rider|King");
        Pay(game, it, "", "saddle");
        Assert.Equal("TT", Turned(game, rider, king));
        Say(game, "", "Rider|Groom|King|Idle");
        Declare(game, it);
        var made = Tokens(game);
        Assert.Equal(("1/2 Green Creature Bear, 1/2 Green Creature Bear", true), (Made(game), made.All(x => x.Tapped && x.Attacking)));
        Assert.DoesNotContain(Offers(game).Skip(Offers(game).Count - 2), x => x.Contains("Groom") || x.Contains("King") || x.Contains("Idle"));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
        Go(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Calamity_not_saddled_copies_nothing()
    {
        var game = Start();
        var it = Enter(game, "Calamity, Galloping Inferno");
        Mine(game);
        Declare(game, it);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("A", "B", "Graveyard,Graveyard,Battlefield", 2)]
    [InlineData("A", "A", "Graveyard,Battlefield,Battlefield", 1)]
    public void Negan_and_the_opponent_each_name_a_creature_of_theirs_to_sacrifice(string you, string they, string zones, int treasures)
    {
        var game = Start(new Do(you), new Do(they));
        var all = new[] { "A", "B", "C" }.Select(x => Foe(game, name: x)).ToArray();
        var mine = Mine(game);
        var it = Play(game, "Negan, the Cold-Blooded", "{2}{R}{W}{B}");
        Assert.Equal(("4/3", zones, Zone.Battlefield, treasures), (PT(game, it), Zones(game, all), In(game, mine), Tokens(game).Count));
        Assert.Equal(("A,B,C", "A,B,C"), (Offer(game), Offer(game, who: P1)));
        game.Sacrifice(P0, mine);
        Settle(game);
        Assert.Equal(treasures, Tokens(game).Count);
        Assert.Contains("Treasure", Made(game));
    }

    [Fact]
    public void Equipoise_phases_out_what_the_other_player_has_more_of()
    {
        var game = Start(new Do("P1|Golem|L1|Big"));
        Play(game, "Equipoise", "{2}{W}");
        Put(game, "Plains");
        Stone(game);
        Mine(game);
        var lands = new[] { "L1", "L2" }.Select(x => Put(game, Thing(x, "", "Land"), P1)).ToArray();
        var (golem, stone) = (Put(game, Golem(), P1), Stone(game, P1));
        var (big, small) = (Foe(game, name: "Big"), Foe(game, name: "Small"));
        var charm = Charm(game, P1);
        Begin(game, Step.Upkeep);
        string Out() => string.Join(",", game.State.All.Where(x => x.PhasedOut).Select(x => x.Card.Name).Order());
        Assert.Equal("Big,Golem,L1", Out());
        Assert.False(game.State.Object(charm).PhasedOut);
        Turn(game, P1, Step.Untap);
        Assert.Equal("", Out());
        Begin(game, Step.Upkeep, P1);
        Assert.Equal("", Out());
    }

    [Fact]
    public void Equipoise_leaves_a_player_with_no_more_than_you_alone()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Equipoise");
        Put(game, "Plains");
        Mine(game);
        Mine(game);
        Put(game, "Plains", P1);
        Foe(game);
        Begin(game, Step.Upkeep);
        Assert.DoesNotContain(game.State.All, x => x.PhasedOut);
    }

    [Fact]
    public void Kitesail_Larcenist_turns_one_permanent_of_each_player_into_Treasure_while_it_stays()
    {
        var game = Start(new Do("Foe|Mine"));
        var (foe, mine, other) = (Foe(game, 3, 3, keywords: "Flying"), Mine(game), Foe(game, name: "Other"));
        var king = Put(game, Legend("King", "{1}"), P1);
        var it = Play(game, "Kitesail Larcenist", "{2}{U}");
        Assert.Equal(("2/3 Flying", "Green Artifact Treasure", "Green Artifact Treasure", "2/2 Green Creature Bear"), (Is(game, it), Looks(game, foe), Looks(game, mine), Looks(game, other)));
        Assert.False(Has(game, foe, "Flying"));
        Assert.Equal("W", Makes(game, mine));
        Assert.Equal(Zone.Graveyard, In(game, mine));
        Dies(game, it);
        Assert.Equal(("3/3 Green Creature Bear", true, Zone.Battlefield), (Looks(game, foe), Has(game, foe, "Flying"), In(game, king)));
    }

    [Fact]
    public void Kitesail_Larcenist_gone_before_its_trigger_resolves_changes_nothing()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Put(game, "Kitesail Larcenist");
        Before(game, () => game.MoveToZone(it, Zone.Graveyard));
        Assert.Equal("2/2 Green Creature Bear", Looks(game, foe));
    }

    [Fact]
    public void Kitesail_Larcenist_is_warded_by_one()
    {
        var game = Start(null, new Do("Kitesail Larcenist"));
        var it = Enter(game, "Kitesail Larcenist");
        As(game, Held(game, "Lightning Bolt", P1), "{R}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        As(game, Held(game, "Lightning Bolt", P1), "{1}{R}", by: P1, left: 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    static int Flips(Game game) => game.Log.Count(x => x is MTGEngine.Core.ChoiceMade { Prompt: "flip" });

    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Risky_Move_goes_round_and_may_cost_its_new_controller_a_creature(bool won)
    {
        var game = Start(new Do("Foe|Mine"), new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var it = Play(game, "Risky Move", "{3}{R}{R}{R}");
        Assert.Equal(0, Flips(game));
        Begin(game, Step.Upkeep);
        Assert.Equal((P0, 0), (Whose(game, it), Flips(game)));
        Toss(game, won);
        Begin(game, Step.Upkeep, P1);
        Assert.Equal((P1, won ? P1 : P0, P0, 1), (Whose(game, it), Whose(game, foe), Whose(game, mine), Flips(game)));
        Dies(game, it);
        Turn(game, P1);
        Assert.Equal(won ? P1 : P0, Whose(game, foe));
    }

    [Theory]
    [InlineData("Giant Beaver")]
    [InlineData("Sky Skiff")]
    [InlineData("none")]
    public void Alacrian_Armory_readies_a_mount_or_vehicle_for_combat(string wants)
    {
        var game = Start();
        var it = Play(game, "Alacrian Armory", "{3}{W}");
        var (mine, foe) = (Mine(game), Foe(game));
        Assert.Equal(("2/3 Vigilance", "2/2"), (Is(game, mine), Is(game, foe)));
        var (beaver, skiff) = (Put(game, "Giant Beaver"), Put(game, "Sky Skiff"));
        Put(game, "Sky Skiff", P1);
        Say(game, "", wants);
        Go(game, Step.BeginCombat);
        Assert.Equal((wants == "Giant Beaver", wants == "Sky Skiff"), (Saddled(game, beaver), Now(game, skiff).IsCreature));
        Assert.Equal("Giant Beaver,Sky Skiff", Offer(game));
        if (wants == "Sky Skiff") Assert.Equal(("2/4", true), (PT(game, skiff), Now(game, skiff).Types.Contains("Artifact")));
        Turn(game, P1);
        Assert.Equal((false, false), (Saddled(game, beaver), Now(game, skiff).IsCreature));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    static bool Saddled(Game game, ObjectId id) => Filters.Matches(game.State, new MTGRulesIR.Model.ObjectFilter(Qualifiers: [new MTGRulesIR.Model.Qualifier("Saddled", Vocabulary: "PermanentDesignation")]), game.State.Object(id), P0, null);

    [Theory]
    [InlineData("{R}", "4/2 Trample")]
    [InlineData("{W}", "4/2 Vigilance")]
    [InlineData("{R}{W}", "4/2 Trample,Vigilance")]
    [InlineData("{G}", "4/2")]
    [InlineData("none", "2/2")]
    public void Aurelia_Exemplar_of_Justice_hones_a_creature_by_its_colors(string cost, string made)
    {
        var game = Start();
        var it = Play(game, "Aurelia, Exemplar of Justice", "{2}{R}{W}");
        var (mine, _) = (Mine(game, cost: cost == "none" ? "{G}" : cost), Foe(game));
        Say(game, "", cost == "none" ? "none" : "Mine");
        Go(game, Step.BeginCombat);
        Assert.Equal((made, "2/5 Flying,Mentor", "Aurelia, Exemplar of Justice,Mine"), (Is(game, mine), Is(game, it), Offer(game)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Fact]
    public void Aurelia_Exemplar_of_Justice_teaches_a_weaker_attacker()
    {
        var game = Start(new Do("Aurelia, Exemplar of Justice|Mine"));
        var it = Enter(game, "Aurelia, Exemplar of Justice");
        var (mine, equal) = (Mine(game), Mine(game, 4, name: "Equal"));
        Declare(game, it, mine, equal);
        Assert.Equal(("4/5 Flying,Mentor,Trample,Vigilance", "3/3", "4/2"), (Is(game, it), PT(game, mine), PT(game, equal)));
    }

    [Theory]
    [InlineData(1, "B", "A,B")]
    [InlineData(0, "A", "")]
    public void Thieving_Sprite_has_a_player_show_a_card_for_each_Faerie_of_yours_and_discard_your_pick(int more, string wants, string shown)
    {
        var game = Start(new Do("P1"), new Do("A|B"));
        for (var i = 0; i < more; i++) Mine(game, type: "Faerie");
        Foe(game, type: "Faerie");
        foreach (var name in new[] { "C", "A", "B" }) Junk(game, P1, name);
        Say(game, "", wants + "|P1");
        var it = Play(game, "Thieving Sprite", "{2}{B}");
        Assert.Equal(("1/1 Flying", wants), (Is(game, it), GraveOf(game, P1)));
        if (shown != "") Assert.Equal(shown, Offer(game));
        Assert.Contains("A,B,C", Offers(game, P1));
    }

    [Fact]
    public void Bala_Ged_Thief_robs_for_itself_and_each_Ally()
    {
        var game = Start(new Do("P1|D|B"), new Do("A|B|C|D"));
        foreach (var name in new[] { "D", "C", "B", "A" }) Junk(game, P1, name);
        var it = Play(game, "Bala Ged Thief", "{3}{B}");
        Assert.Equal(("2/2", "A"), (PT(game, it), GraveOf(game, P1)));
        Come(game, Body("Theirs", type: "Ally"), P1);
        Come(game, Body("Plain"));
        Assert.Equal("A", GraveOf(game, P1));
        Come(game, Body("Friend", type: "Ally"));
        Assert.Equal(("A,B", "B,C"), (GraveOf(game, P1), Offer(game)));
        Come(game, Body("Last", type: "Ally"));
        Assert.Equal("A,B,D", GraveOf(game, P1));
    }

    [Fact]
    public void Feldon_Ronom_Excavator_digs_out_as_many_cards_as_the_damage_dealt_him_and_keeps_one_a_turn()
    {
        var game = Start(new Do("Ox"));
        var it = Play(game, "Feldon, Ronom Excavator", "{1}{R}");
        Assert.Equal("2/2 Haste", Is(game, it));
        Count(game, it, "+1/+1", 5);
        var cards = Deck(game, "Forest Ox:3 Cat:1 Deep:1");
        var foe = Foe(game);
        Turn(game, P1);
        Hit(game, foe, it, 3);
        Assert.Equal(("Exile,Exile,Exile", "Cat,Forest,Ox", "Deep"), (Zones(game, cards[..3]), Offer(game), Topmost(game)));
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (it, foe)));
        Turn(game, P0);
        Assert.False(CanCast(game, cards[2]));
        Assert.False(CanCast(game, cards[0]));
        Assert.False(For(game, cards[1], "{2}"));
        Assert.True(For(game, cards[1], "{3}"));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, cards[1], "{3}"));
    }

    [Fact]
    public void Feldon_Ronom_Excavator_lets_a_land_be_played_and_the_card_of_your_own_turn_lasts_through_the_next()
    {
        var game = Start(new Do("Forest"));
        var it = Enter(game, "Feldon, Ronom Excavator");
        Count(game, it, "+1/+1", 5);
        var cards = Deck(game, "Forest Ox:3");
        Hit(game, Foe(game), it, 2);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(CanCast(game, cards[0]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, cards[0]));
    }

    [Theory]
    [InlineData("Man")]
    [InlineData("Engine")]
    public void Opportunistic_Dragon_holds_a_Human_or_artifact_that_can_do_nothing_while_it_stays(string wants)
    {
        var game = Start(new Do(wants));
        var man = Foe(game, 2, 2, "Man", "Human", keywords: "Flying");
        var engine = Put(game, Golem("Engine") with { Keywords = ["Vigilance"] }, P1);
        Foe(game);
        Mine(game, type: "Human");
        var it = Play(game, "Opportunistic Dragon", "{2}{R}{R}");
        var taken = wants == "Man" ? man : engine;
        Assert.Equal(("4/3 Flying", P0, "2/2", "Engine,Man"), (Is(game, it), Whose(game, taken), Is(game, taken), Offer(game)));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("", Declare(game, taken));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        var foe = Foe(game, name: "Attacker");
        Declare(game, foe);
        Assert.Equal("", Blocks(game, (taken, foe)));
        game.Emit(new CombatEnded());
        game.Emit(new ControlChanged(it, P1));
        Settle(game);
        Assert.Equal(P0, Whose(game, taken));
        Dies(game, it);
        Assert.Equal((P1, wants == "Man" ? "2/2 Flying" : "2/2 Vigilance"), (Whose(game, taken), Is(game, taken)));
        game.Emit(new SummoningSicknessCleared(P1));
        Assert.Equal(wants, Declare(game, taken));
    }

    [Fact]
    public void Super_Adaptoid_takes_on_the_abilities_of_another_creature_as_counters()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, keywords: "Haste Flying FirstStrike DoubleStrike Deathtouch Indestructible Lifelink Menace Reach Trample Vigilance");
        var it = Play(game, "Super-Adaptoid", "{2}");
        Assert.Equal(("1/2", "Deathtouch,DoubleStrike,FirstStrike,Flying,Haste,Indestructible,Lifelink,Menace,Reach,Trample,Vigilance"), (PT(game, it), Is(game, it).Split(' ')[1]));
        Assert.Equal(11, game.State.Object(it).CountersInAll);
        Put(game, Legend("King", "{1}"), P0);
        Put(game, Legend("Foreign", "{1}"), P1);
        Put(game, Thing("Ring", "{1}", "Artifact") with { Supertypes = ["Legendary"] }, P0);
        Assert.Equal("2/2", PT(game, it));
        Dies(game, foe);
        Assert.True(Has(game, it, "Flying"));
    }

    [Fact]
    public void Super_Adaptoid_adds_only_what_it_lacks_as_it_attacks()
    {
        var game = Start(new Do("Foe|Other"));
        var foe = Foe(game, keywords: "Flying");
        var it = Play(game, "Super-Adaptoid", "{2}");
        Assert.Equal("1/2 Flying", Is(game, it));
        Foe(game, name: "Other", keywords: "Flying Trample");
        Say(game, "", "Other");
        Declare(game, it);
        Assert.Equal(("1/2 Flying,Trample", 1, 1), (Is(game, it), Counters(game, it, "flying"), Counters(game, it, "trample")));
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Plains")]
    [InlineData("Giant Beaver")]
    public void Frontier_Seeker_finds_a_mount_or_a_Plains_whichever_you_want(string wants)
    {
        var game = Start(new Do(wants));
        Deck(game, "Ox:3 Plains Forest Plains");
        Top(game, "Giant Beaver");
        Enter(game, "Frontier Seeker");
        Assert.Equal((wants, "Giant Beaver,Plains,Plains"), (HandOf(game), Offer(game)));
        Assert.Equal(wants == "Plains" ? "Forest,Giant Beaver,Ox,Plains" : "Forest,Ox,Plains,Plains", Bottoms(game, 4));
    }

    [Theory]
    [InlineData("A|B", "TTU")]
    [InlineData("none", "UUT")]
    public void Sky_Skiff_is_crewed_by_all_the_creatures_named_and_by_no_more_than_it_takes_where_none_are(string named, string turned)
    {
        var game = Start();
        Say(game, "crew", named);
        var it = Put(game, "Sky Skiff");
        ObjectId[] crew = [Mine(game, 2, name: "A"), Mine(game, 1, name: "B"), Mine(game, 3, name: "C")];
        Pay(game, it, "", "crew");
        Assert.Equal((turned, true), (Turned(game, crew), Now(game, it).IsCreature));
    }
}
