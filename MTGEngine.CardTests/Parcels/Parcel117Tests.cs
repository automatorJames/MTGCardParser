using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 117: abilities of several steps, where a later one depends on what the one before it did.</summary>
public sealed class Parcel117Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        /// <summary>What the next choices of targets and cards name, one after the other.</summary>
        public readonly Queue<string> Next = [];

        /// <summary>A part of each option the next choices of one take, one after the other.</summary>
        public readonly Queue<string> Options = [];

        /// <summary>The next answers to yes or no, one after the other.</summary>
        public readonly Queue<bool> Yeses = [];

        /// <summary>What it does with priority while the engine plays a turn: the first of these it can; else it passes.</summary>
        public Func<GameState, LegalAction, bool> Acts;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseTargets { Candidates: var candidates, Max: var max } && Next.Count > 0)
            {
                var wanted = Next.Dequeue().Split('|').ToList();
                return DecisionResponse.Of(candidates.Where(x => wanted.Contains(Name(state, x))).OrderBy(x => wanted.IndexOf(Name(state, x))).Take(max));
            }
            if (decision is ChooseOne choice && Options.Count > 0)
            {
                var wanted = Options.Dequeue();
                return DecisionResponse.Choose(Math.Max(0, choice.Options.FindIndex(x => x.Contains(wanted, StringComparison.OrdinalIgnoreCase))));
            }
            if (decision is YesNo && Yeses.Count > 0)
                return new DecisionResponse(Yes: Yeses.Dequeue());
            if (decision is ChooseAction { Paying: null } action && Acts is not null)
                return DecisionResponse.Choose(Math.Max(0, action.Options.FindIndex(x => Acts(state, x))));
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

    /// <summary>The next choices of targets and cards name these, one after the other.</summary>
    static void Then(Game game, params string[] picks)
    {
        foreach (var pick in picks) Of(game).Next.Enqueue(pick);
    }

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "CumulativeUpkeep" or "Vanishing" or "Foretell" or "Firebending" or "LivingMetal" or "Crew" or "Hideaway" or "Unearth" or "Typecycling")).Order());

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

    static int Shuffles(Game game, PlayerId? of = null) => game.Log.OfType<LibraryShuffled>().Count(x => x.Player == (of ?? P0));

    static string Pooled(Game game, PlayerId? of = null)
    {
        var pool = game.State.Player(of ?? P0).Pool;
        return string.Concat(Colors.All.Select(x => new string(ManaCost.Symbol(x)[0], pool.Colored.GetValueOrDefault(x)))) + new string('C', pool.Total - Colors.All.Sum(x => pool.Colored.GetValueOrDefault(x)));
    }

    static string Lives(Game game) => $"{Life(game)}:{Life(game, P1)}";

    static string ExileOf(Game game, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).ZoneList(Zone.Exile).Select(x => game.State.Object(x).Card.Name).Order());

    static string TopOf(Game game, int count, PlayerId? of = null) => string.Join(",", game.State.Player(of ?? P0).Library.Take(count).Select(x => game.State.Object(x).Card.Name));

    /// <summary>Everything asked so far, for whoever mends a play.</summary>
    static string Told(Game game, PlayerId? who = null) => string.Join("\n", Of(game, who).Asked.Select(x => $"{x.GetType().Name}: {x.Prompt} {(x is ChooseOne one ? string.Join("/", one.Options) : x is ChooseTargets t ? string.Join("/", t.Candidates.Select(c => Name(game.State, c))) : "")}"));

    /// <summary>Takes all but this many cards from a library.</summary>
    static void Thin(Game game, int left, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    public void End_Blaze_Epiphany_exiles_as_many_cards_as_the_dead_creature_had_power_and_one_may_be_played(int toughness, bool later)
    {
        var game = Start(new Do("Foe|Elk"));
        var foe = Foe(game, 3, toughness);
        var cards = Deck(game, "Ox:1 Elk:1 Cat:1 Dog:1");
        As(game, "End-Blaze Epiphany", "{2}{R}");
        if (later)
        {
            Assert.Equal((2, "Library,Library,Library,Library"), (Damage(game, foe), Zones(game, cards)));
            Dies(game, foe);
        }
        Assert.Equal((Zone.Graveyard, "Exile,Exile,Exile,Library"), (In(game, foe), Zones(game, cards)));
        Assert.Equal((false, true, false), (CanCast(game, cards[0]), CanCast(game, cards[1]), CanCast(game, cards[2])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true), (CanCast(game, cards[0]), CanCast(game, cards[1])));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, cards[1]));
    }

    [Fact]
    public void End_Blaze_Epiphany_has_nothing_of_a_creature_that_dies_in_a_later_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 4);
        As(game, "End-Blaze Epiphany", "{1}{R}");
        Turn(game, P1);
        Dies(game, foe);
        Assert.Equal((Zone.Graveyard, ""), (In(game, foe), ExileOf(game)));
    }

    [Theory]
    [InlineData(true, "4/4", "Even,Small", "Even")]
    [InlineData(false, "3/3", "Small", "Small")]
    public void Kamiz_lets_an_attacker_through_that_connives_and_gives_a_weaker_one_double_strike(bool spell, string big, string offered, string twice)
    {
        var game = Start(new Do("Big|Even|Small|Junk"));
        Play(game, "Kamiz, Obscura Oculus", "{1}{W}{U}{B}");
        if (spell) Junk(game);
        var (it, even, small, huge) = (Mine(game, 3, 3, "Big"), Mine(game, 3, 3, "Even"), Mine(game, 1, 1, "Small"), Mine(game, 5, 5, "Huge"));
        Mine(game, 1, 1, "Home");
        var foe = Foe(game, 9, 9);
        Declare(game, it, even, small, huge);
        Assert.Equal((big, offered, "1-1"), (PT(game, it), Offer(game), Flow(game)));
        Assert.Equal(twice, string.Join(",", new[] { it, even, small, huge }.Where(x => Has(game, x, "DoubleStrike")).Select(x => game.State.Object(x).Card.Name)));
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P1);
        Assert.False(Has(game, even, "DoubleStrike") || Has(game, small, "DoubleStrike"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Daretti_Rocketeer_Engineer_trades_an_artifact_for_one_in_the_graveyard(bool yes)
    {
        var game = Start(new Do("Relic|Stone", yes: yes));
        var stone = Stone(game);
        var relic = Grave(game, Thing("Relic", "{5}", "Artifact"));
        Grave(game, Thing("Theirs", "{6}", "Artifact"), P1);
        Grave(game, Bear);
        var it = Play(game, "Daretti, Rocketeer Engineer", "{4}{R}");
        Assert.Equal(yes ? ("5/5", "Battlefield,Graveyard") : ("2/5", "Graveyard,Battlefield"), (PT(game, it), Zones(game, relic, stone)));
        if (!yes) return;
        Declare(game, it);
        Assert.Equal(("2/5", "Graveyard,Battlefield"), (PT(game, it), Zones(game, relic, stone)));
    }

    [Fact]
    public void Daretti_Rocketeer_Engineer_returns_nothing_without_an_artifact_to_sacrifice()
    {
        var game = Start();
        var relic = Grave(game, Thing("Relic", "{5}", "Artifact"));
        var it = Enter(game, "Daretti, Rocketeer Engineer");
        Assert.Equal(("0/5", Zone.Graveyard), (PT(game, it), In(game, relic)));
    }

    [Theory]
    [InlineData(3, true, true, false)]
    [InlineData(3, false, true, true)]
    [InlineData(2, true, true, true)]
    [InlineData(2, false, true, false)]
    [InlineData(2, true, false, false)]
    public void The_Seventh_Doctor_casts_the_chosen_card_if_the_guess_is_wrong_and_investigates_otherwise(int value, bool guess, bool wants, bool cast)
    {
        var game = Start(new Do("Ox", yes: wants), new Do(yes: guess));
        var it = Play(game, "The Seventh Doctor", "{3}{W}{U}");
        Stone(game);
        Stone(game);
        Stone(game, P1);
        var ox = Held(game, Creature("Ox", cost: $"{{{value}}}"));
        var other = Held(game, Creature("Elk", cost: "{9}"));
        Pool(game, "");
        Declare(game, it);
        Assert.Equal((cast ? Zone.Battlefield : Zone.Hand, Zone.Hand, cast ? "" : "Colorless Artifact Clue"), (In(game, ox), In(game, other), Made(game)));
        if (cast) return;
        Pay(game, Tokens(game).Single().Id, "{2}");
        Assert.Equal((3, 0), (Hand(game), Tokens(game).Count));
    }

    [Fact]
    public void The_Motherlode_Excavator_counts_nonbasic_lands_and_pays_to_destroy_one()
    {
        var game = Start(new Do("Taiga"));
        foreach (var land in new[] { "Taiga", "Wasteland", "Badlands", "Strip Mine", "Plains", "Plains" }) Put(game, land, P1);
        Tire(game, Put(game, "Tundra"));
        var it = Play(game, "The Motherlode, Excavator", "{3}{R}{R}");
        Assert.Equal((4, 0), (game.P0().Energy, game.P1().Energy));
        var (foe, bird) = (Foe(game), Foe(game, name: "Bird", keywords: "Flying"));
        Declare(game, it);
        Assert.Equal((0, 0, "Badlands,Strip Mine,Taiga,Wasteland", "Bird"), (game.P0().Energy, On(game, "Taiga", P1), Offer(game), Blocks(game, (foe, it), (bird, it))));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal((1, 1, 1, "Foe,Bird"), (On(game, "Badlands", P1), On(game, "Strip Mine", P1), On(game, "Wasteland", P1), Blocks(game, (foe, it), (bird, it))));
    }

    [Theory]
    [InlineData("creature", "Ox", "Rune")]
    [InlineData("instant", "Rune", "Ox")]
    [InlineData("land", "", "Ox,Rune")]
    public void Alrund_takes_the_revealed_cards_of_a_type_named_before(string type, string taken, string bottom)
    {
        var game = Start(new Do(says: type));
        var it = Play(game, "Alrund, God of the Cosmos // Hakka, Whispering Raven", "{3}{U}{U}");
        Assert.Equal("1/1", PT(game, it));
        Deck(game, "Ox:1 Rune:1:Instant Elk:1");
        Begin(game, Step.End);
        Assert.Equal((taken, "Elk", bottom), (HandOf(game), TopOf(game, 1), Bottoms(game, type == "land" ? 2 : 1)));
        Assert.Equal(taken == "" ? "1/1" : "2/2", PT(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal("Elk", TopOf(game, 1));
    }

    [Fact]
    public void Alrund_grows_with_cards_in_hand_and_foretold_ones()
    {
        var game = Start();
        var it = Put(game, "Alrund, God of the Cosmos // Hakka, Whispering Raven");
        var doom = Held(game, "Doomskar");
        Junk(game);
        Junk(game, P1);
        Assert.Equal("3/3", PT(game, it));
        As(game, doom, "{2}", "foretell");
        Assert.Equal(("3/3", Zone.Exile, 1), (PT(game, it), In(game, doom), Hand(game)));
        Put(game, Bear, P0, Zone.Exile);
        Assert.Equal("3/3", PT(game, it));
    }

    [Fact]
    public void Hakka_returns_to_hand_and_scries_two_when_it_hits()
    {
        var game = Start();
        var it = Back(game, "Alrund, God of the Cosmos // Hakka, Whispering Raven", "{1}{U}");
        Assert.Equal("2/3 Flying", Is(game, it));
        Declare(game, it);
        Strike(game);
        Assert.Equal((18, Zone.Hand, "2"), (Life(game, P1), In(game, it), Scried(game)));
    }

    [Theory]
    [InlineData("Plains", "")]
    [InlineData("Swamp", "Foe")]
    public void Illusionary_Presence_gains_the_landwalk_of_the_chosen_type_for_the_turn(string type, string blocks)
    {
        var game = Start(new Do(says: type));
        var it = Play(game, "Illusionary Presence", "{1}{U}{U}");
        var foe = Foe(game);
        Put(game, "Plains", P1);
        ObjectId[] islands = [Put(game, "Island"), Put(game, "Island"), Put(game, "Island")];
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((1, 1), (Counters(game, it, "age"), islands.Count(x => Tapped(game, x))));
        Assert.NotEqual("", Kw(game, it));
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, (foe, it)));
        Turn(game, P1);
        Assert.Equal("", Kw(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, "TTT"), (Counters(game, it, "age"), Turned(game, islands)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("P1", 17, 3)]
    [InlineData("Jace Beleren", 20, 0)]
    public void Vial_Smasher_hits_an_opponent_or_their_planeswalker_for_the_first_spell_of_a_turn(string wants, int life, int loyalty)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Vial Smasher the Fierce", "{1}{B}{R}");
        Assert.True(Has(game, it, "Partner"));
        var jace = Put(game, "Jace Beleren", P1);
        Turn(game, P0);
        Spell(game, "{3}");
        Assert.Equal((life, loyalty), (Life(game, P1), Counters(game, jace, "loyalty")));
        Spell(game, "{5}");
        Assert.Equal(life, Life(game, P1));
        Turn(game, P1);
        Spell(game, "{4}", by: P1);
        Assert.Equal((20, life), (Life(game), Life(game, P1)));
        Say(game, "", "P1");
        Spell(game, "{2}");
        Assert.Equal(life - 2, Life(game, P1));
    }

    [Fact]
    public void Leori_copies_the_abilities_of_planeswalkers_of_the_chosen_type_for_the_turn()
    {
        var game = Start(new Do("P1", says: "Chandra"));
        var it = Play(game, "Leori, Sparktouched Hunter", "{U}{R}{W}");
        Assert.Equal("3/3 Flying,Vigilance", Is(game, it));
        var (chandra, ajani) = (Put(game, "Chandra Nalaar"), Put(game, "Ajani Goldmane"));
        Declare(game, it);
        Strike(game);
        Begin(game, Step.Main2);
        Assert.Equal("20:17", Lives(game));
        Use(game, chandra, "1 damage");
        Use(game, ajani, "gain 2 life");
        Assert.Equal(("22:15", 7, 5), (Lives(game), Counters(game, chandra, "loyalty"), Counters(game, ajani, "loyalty")));
        Turn(game, P1);
        Turn(game, P0);
        Use(game, chandra, "1 damage");
        Assert.Equal("22:14", Lives(game));
    }

    [Fact]
    public void Leori_copies_with_the_same_X_and_a_new_target()
    {
        var game = Start(new Do("Foe", number: 2, says: "Chandra"));
        var it = Put(game, "Leori, Sparktouched Hunter");
        var (chandra, foe, other) = (Put(game, "Chandra Nalaar"), Foe(game, 5, 5), Foe(game, 5, 5, "Other"));
        Hit(game, it, P1, 3);
        Mana(game);
        game.Take(Abilities(game, chandra).First(x => x.Text.Contains("X damage", StringComparison.OrdinalIgnoreCase)), P0);
        Say(game, "", "Other");
        Settle(game);
        Assert.Equal((2, 2, 4), (Damage(game, foe), Damage(game, other), Counters(game, chandra, "loyalty")));
    }

    [Fact]
    public void Wildfire_Devils_exile_and_copy_a_spell_from_the_graveyard_of_a_player_at_random()
    {
        var game = Start(null, new Do("Divination"));
        for (var i = 0; i < 10; i++)
        {
            Grave(game, "Angel's Mercy");
            Grave(game, "Divination", P1);
        }
        Grave(game, "Opt", P1);
        Grave(game, Bear);
        Play(game, "Wildfire Devils", "{3}{R}");
        Assert.Equal(1, game.State.All.Count(x => x.Zone == Zone.Exile));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, game.State.All.Count(x => x.Zone == Zone.Exile));
        for (var i = 0; i < 9; i++) Turn(game, P0, Step.Upkeep);
        var (mine, theirs) = (game.P0().ZoneList(Zone.Exile).Count, game.P1().ZoneList(Zone.Exile).Count);
        Assert.Equal((10, true, true), (mine + theirs, mine > 0, theirs > 0));
        Assert.Equal((20 + 7 * mine, 2 * theirs, 0), (Life(game), Hand(game), Hand(game, P1)));
        Assert.DoesNotContain("Opt", ExileOf(game, P1));
    }

    [Theory]
    [InlineData(0, 1, 2, true, 0)]
    [InlineData(0, 2, 2, true, -1)]
    [InlineData(0, 2, 1, true, -1)]
    [InlineData(0, 1, 2, false, -1)]
    [InlineData(1, 2, 1, true, 1)]
    [InlineData(1, 1, 2, true, -1)]
    public void Oath_of_Druids_gives_the_player_with_fewer_creatures_the_next_of_their_library(int active, int mine, int theirs, bool yes, int finds)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        Play(game, "Oath of Druids", "{1}{G}");
        for (var i = 0; i < mine; i++) Mine(game);
        for (var i = 0; i < theirs; i++) Foe(game);
        Deck(game, "Rune:1:Instant Forest Ox:4 Elk:1");
        Deck(game, "Rune:1:Instant Plains Ox:4 Elk:1", P1);
        Turn(game, new PlayerId(active), Step.Upkeep);
        foreach (var who in new[] { P0, P1 })
            Assert.Equal(who.Value == finds ? (1, 2, "Elk") : (0, 0, "Rune"), (On(game, "Ox", who), game.State.Player(who).Graveyard.Count, TopOf(game, 1, who)));
    }

    [Theory]
    [InlineData(0, 1, 2, true, 0)]
    [InlineData(0, 2, 2, true, -1)]
    [InlineData(0, 1, 2, false, -1)]
    [InlineData(1, 2, 1, true, 1)]
    [InlineData(1, 1, 2, true, -1)]
    [InlineData(0, 0, 1, true, 0)]
    public void Oath_of_Scholars_gives_the_player_with_fewer_cards_a_new_hand(int active, int mine, int theirs, bool yes, int finds)
    {
        var game = Start(new Do(yes: yes), new Do(yes: yes));
        Play(game, "Oath of Scholars", "{3}{U}");
        for (var i = 0; i < mine; i++) Junk(game);
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        Turn(game, new PlayerId(active), Step.Upkeep);
        Assert.Equal((finds == 0 ? $"3-{mine}" : "0-0", finds == 1 ? $"3-{theirs}" : "0-0"), (Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData("must be blocked", "", "Foe")]
    [InlineData("must be blocked", "Foe,Other", "Foe,Other")]
    [InlineData("more than one", "", "")]
    [InlineData("more than one", "Foe,Other", "Foe")]
    public void Glorfindel_grows_with_a_scry_and_must_or_can_hardly_be_blocked(string mode, string wants, string blocks)
    {
        var game = Start(new Do(says: mode));
        var it = Play(game, "Glorfindel, Dauntless Rescuer", "{2}{G}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Tire(game, other);
        As(game, "Opt", "{U}");
        Assert.Equal("4/3", PT(game, it));
        if (wants != "") game.Emit(new Untapped(other));
        Declare(game, it);
        Assert.Equal(blocks, Blocks(game, wants == "" ? [] : [(foe, it), (other, it)]));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal("3/2", PT(game, it));
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(wants == "" ? "" : "Foe,Other", Blocks(game, wants == "" ? [] : [(foe, it), (other, it)]));
    }

    [Theory]
    [InlineData(5, "Spider", "")]
    [InlineData(2, "Spider", "Foe")]
    [InlineData(5, "Plain", "Foe")]
    [InlineData(2, "Tadeas, Juniper Ascendant", "")]
    public void Tadeas_untaps_attackers_with_reach_that_greater_power_cannot_block(int power, string blocked, string blocks)
    {
        var game = Start();
        var it = Play(game, "Tadeas, Juniper Ascendant", "{2}{G}{W}");
        Assert.Equal("1/3 Hexproof,Reach", Is(game, it));
        var (spider, plain) = (Mine(game, 2, 4, "Spider", keywords: "Reach"), Mine(game, 2, 4, "Plain"));
        var foe = Foe(game, power, 5);
        Declare(game, it, spider, plain);
        Assert.Equal(("UUT", "1/3 Reach"), (Turned(game, it, spider, plain), Is(game, it)));
        Assert.Equal(blocks, Blocks(game, (foe, new[] { it, spider, plain }.Single(x => game.State.Object(x).Card.Name == blocked))));
        Strike(game);
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Tadeas_has_no_say_in_a_later_combat_of_the_turn()
    {
        var game = Start();
        var it = Put(game, "Tadeas, Juniper Ascendant");
        var spider = Mine(game, 2, 4, "Spider", keywords: "Reach");
        var foe = Foe(game, 5, 5);
        Declare(game, spider);
        Dies(game, it);
        Assert.Equal("", Blocks(game, (foe, spider)));
        Strike(game);
        Go(game, Step.Main2);
        Declare(game, spider);
        Assert.Equal("Foe", Blocks(game, (foe, spider)));
    }

    [Theory]
    [InlineData(1, "", true)]
    [InlineData(1, "Glorious Anthem", true)]
    [InlineData(2, "", false)]
    public void Rapid_Augmenter_hastens_creatures_of_base_power_one(int power, string beside, bool haste)
    {
        var game = Start();
        var it = Play(game, "Rapid Augmenter", "{1}{U}{R}");
        Assert.Equal("1/3 Haste", Is(game, it));
        if (beside != "") Put(game, beside);
        var mouse = As(game, Creature("Mouse", power, 1), "{1}{G}");
        Assert.Equal((haste, 0), (Has(game, mouse, "Haste"), Counters(game, it)));
        Turn(game, P1);
        Assert.False(Has(game, mouse, "Haste"));
        Assert.False(Has(game, As(game, Creature("Theirs", 1, 1), "{1}{G}", by: P1), "Haste"));
    }

    [Fact]
    public void Rapid_Augmenter_grows_and_slips_through_when_a_creature_comes_uncast()
    {
        var game = Start();
        var it = Put(game, "Rapid Augmenter");
        var foe = Foe(game);
        Assert.Equal(0, Counters(game, it));
        As(game, "Raise the Alarm", "{1}{W}");
        Assert.Equal(("3/5", "1/1 Haste; 1/1 Haste"), (PT(game, it), Is(game, [.. Tokens(game).Select(x => x.Id)])));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(("3/5", "Foe"), (PT(game, it), Blocks(game, (foe, it))));
    }

    [Fact]
    public void Razzle_Dazzler_grows_and_slips_through_with_the_second_spell_of_a_turn()
    {
        var game = Start();
        var it = Play(game, "Razzle-Dazzler", "{1}{U}");
        var foe = Foe(game);
        Turn(game, P0);
        Spell(game, "{1}");
        Assert.Equal("1/2", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("2/3", PT(game, it));
        Spell(game, "{1}");
        Assert.Equal("2/3", PT(game, it));
        Declare(game, it);
        Assert.Equal("", Blocks(game, (foe, it)));
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it)));
    }

    [Theory]
    [InlineData("FirstStrike")]
    [InlineData("Flying")]
    [InlineData("Deathtouch")]
    [InlineData("DoubleStrike")]
    [InlineData("Haste")]
    [InlineData("Hexproof")]
    [InlineData("Indestructible")]
    [InlineData("Lifelink")]
    [InlineData("Menace")]
    [InlineData("Reach")]
    [InlineData("Skulk")]
    [InlineData("Trample")]
    [InlineData("Vigilance")]
    public void Odric_Lunarch_Marshal_shares_an_ability_at_each_combat(string keyword)
    {
        var game = Start();
        var it = Play(game, "Odric, Lunarch Marshal", "{3}{W}");
        var (mine, foe) = (Mine(game), Foe(game, keywords: keyword));
        Go(game, Step.BeginCombat);
        Assert.Equal(("", ""), (Kw(game, it), Kw(game, mine)));
        var bearer = Mine(game, keywords: keyword, name: "Bearer");
        var plain = Foe(game, name: "Plain");
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        var late = Mine(game, name: "Late");
        Dies(game, bearer);
        Assert.Equal((keyword, keyword, "", ""), (Kw(game, it), Kw(game, mine), Kw(game, plain), Kw(game, late)));
        Turn(game, P0);
        Assert.Equal(("", ""), (Kw(game, it), Kw(game, mine)));
    }

    [Fact]
    public void Odric_Lunarch_Marshal_shares_hexproof_from_a_color()
    {
        var game = Start();
        Put(game, "Knight of Grace");
        var (it, mine) = (Put(game, "Odric, Lunarch Marshal"), Mine(game));
        Go(game, Step.BeginCombat);
        Assert.Equal(("FirstStrike,HexproofFromBlack", "FirstStrike,HexproofFromBlack"), (Kw(game, it), Kw(game, mine)));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("FirstStrike")]
    [InlineData("DoubleStrike")]
    [InlineData("Deathtouch")]
    [InlineData("Indestructible")]
    [InlineData("Lifelink")]
    [InlineData("Menace")]
    [InlineData("Trample")]
    [InlineData("Haste", false)]
    public void Thunderous_Orator_borrows_an_ability_as_it_attacks(string keyword, bool gains = true)
    {
        var game = Start();
        var it = Play(game, "Thunderous Orator", "{1}{W}");
        Foe(game, keywords: "Flying Menace Trample Lifelink DoubleStrike FirstStrike Deathtouch Indestructible");
        Declare(game, it);
        Assert.Equal(("2/2 Vigilance", false), (Is(game, it), Tapped(game, it)));
        Mine(game, keywords: keyword);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(gains ? string.Join(",", new[] { keyword, "Vigilance" }.Order()) : "Vigilance", Kw(game, it));
        Turn(game, P1);
        Assert.Equal("Vigilance", Kw(game, it));
    }

    [Theory]
    [InlineData("Flying")]
    [InlineData("FirstStrike")]
    [InlineData("DoubleStrike")]
    [InlineData("Deathtouch")]
    [InlineData("Hexproof")]
    [InlineData("Indestructible")]
    [InlineData("Lifelink")]
    [InlineData("Menace")]
    [InlineData("Reach")]
    [InlineData("Trample")]
    [InlineData("Vigilance")]
    [InlineData("Haste", false)]
    public void Bleeding_Effect_lends_the_abilities_of_creature_cards_in_your_graveyard(string keyword, bool gains = true)
    {
        var game = Start();
        Play(game, "Bleeding Effect", "{2}{W}{B}");
        var (mine, foe) = (Mine(game), Foe(game));
        Grave(game, Body("Theirs", keywords: keyword), P1);
        Grave(game, Thing("Stone", "{1}", "Artifact") with { Keywords = [keyword] });
        Go(game, Step.BeginCombat);
        Assert.Equal("", Kw(game, mine));
        Grave(game, Body("Dead", keywords: keyword));
        Turn(game, P1);
        Go(game, Step.BeginCombat);
        Assert.Equal("", Kw(game, mine));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal((gains ? keyword : "", ""), (Kw(game, mine), Kw(game, foe)));
        Turn(game, P1);
        Assert.Equal("", Kw(game, mine));
    }

    [Theory]
    [InlineData("Flying", 1)]
    [InlineData("FirstStrike", 1)]
    [InlineData("DoubleStrike", 1)]
    [InlineData("Deathtouch", 1)]
    [InlineData("Hexproof", 1)]
    [InlineData("Indestructible", 1)]
    [InlineData("Lifelink", 1)]
    [InlineData("Menace", 1)]
    [InlineData("Reach", 1)]
    [InlineData("Trample", 1)]
    [InlineData("Vigilance", 1)]
    [InlineData("Flying Menace Trample", 3)]
    [InlineData("Haste", 0)]
    [InlineData("", 0)]
    public void Kathril_puts_a_counter_for_each_ability_in_your_graveyard_and_grows(string keywords, int counters)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        Grave(game, Body("Dead", keywords: keywords));
        Grave(game, Body("Dead again", keywords: keywords));
        Grave(game, Body("Theirs", keywords: "Flying Reach"), P1);
        var it = Play(game, "Kathril, Aspect Warper", "{2}{W}{B}{G}");
        Assert.Equal((counters, $"{3 + counters}/{3 + counters}", ""), (Counters(game, it), Is(game, it), Kw(game, foe)));
        Turn(game, P1);
        Assert.Equal(counters == 0 ? "" : string.Join(",", keywords.Split(' ').Order()), Kw(game, mine));
        if (counters > 0) Assert.Equal("Kathril, Aspect Warper,Mine", Offer(game));
    }

    [Theory]
    [InlineData("{5}", "Elk:1", true)]
    [InlineData("{5}", "Plains", false)]
    [InlineData("{4}", "Elk:1", null)]
    public void Gandalf_Westward_Voyager_copies_a_great_spell_that_shares_a_type(string cost, string top, bool? shares)
    {
        var game = Start();
        Play(game, "Gandalf, Westward Voyager", "{3}{G}{U}");
        Deck(game, top, P1);
        As(game, Creature("Ox", cost: cost), cost);
        Assert.Equal((shares is true ? 2 : 1, shares is true ? 1 : 0), (On(game, "Ox"), Tokens(game).Count));
        Assert.Equal((shares is false ? 1 : 0, shares is true ? "Elk" : ""), (Hand(game), HandOf(game, P1)));
    }

    [Fact]
    public void Gandalf_Westward_Voyager_lets_the_copy_have_a_new_target()
    {
        var game = Start(new Do("P1"));
        Put(game, "Gandalf, Westward Voyager");
        Deck(game, "Rune:1:Sorcery", P1);
        As(game, "Lava Axe", "{4}{R}", settle: false);
        Say(game, "", "P0");
        Settle(game);
        Assert.Equal(("15:15", "Rune"), (Lives(game), HandOf(game, P1)));
    }

    [Fact]
    public void Territorial_Hellkite_must_attack_an_opponent_it_did_not_attack_last_time()
    {
        var game = Start();
        var it = Play(game, "Territorial Hellkite", "{2}{R}{R}");
        Assert.Equal("6/5 Flying,Haste", Is(game, it));
        Assert.Equal("Territorial Hellkite", Declare(game));
        Strike(game);
        Turn(game, P1, Step.BeginCombat);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal(("", true), (Declare(game, it), Tapped(game, it)));
        Turn(game, P1, Step.BeginCombat);
        Turn(game, P0, Step.Untap, Step.Main1);
        Assert.Equal("Territorial Hellkite", Declare(game));
    }

    [Fact]
    public void Harvestrite_Host_strengthens_a_creature_for_each_rabbit_and_draws_the_second_time()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Play(game, "Harvestrite Host", "{2}{W}");
        Assert.Equal(("3/2", "0-0"), (PT(game, mine), Flow(game)));
        Come(game, Creature("Cat", type: "Cat"));
        Come(game, Creature("Theirs", type: "Rabbit"), P1);
        Assert.Equal(("3/2", "0-0"), (PT(game, mine), Flow(game)));
        Come(game, Creature("Hare", type: "Rabbit"));
        Assert.Equal(("4/2", "1-0"), (PT(game, mine), Flow(game)));
        Come(game, Creature("Hare", type: "Rabbit"));
        Assert.Equal(("5/2", "1-0"), (PT(game, mine), Flow(game)));
        Turn(game, P0);
        Come(game, Creature("Hare", type: "Rabbit"));
        Assert.Equal(("3/2", "1-0"), (PT(game, mine), Flow(game)));
    }

    [Fact]
    public void Prowl_Stoic_Strategist_exiles_a_tapped_creature_and_converts_when_it_is_played()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Prowl, Stoic Strategist // Prowl, Pursuit Vehicle", "{3}{W}");
        var (foe, awake, mine) = (Foe(game), Foe(game, name: "Awake"), Mine(game));
        Tire(game, foe);
        Declare(game, it, mine);
        Assert.Equal(("Foe,Mine", Zone.Exile, "3/3 White Artifact Creature Robot"), (Offer(game), In(game, foe), Looks(game, it)));
        Turn(game, P1);
        Assert.Equal((false, 0), (CanCast(game, foe), Hand(game)));
        As(game, foe, "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, 1, "White Artifact Vehicle"), (In(game, foe), Hand(game), Looks(game, it)));
    }

    [Fact]
    public void Prowl_Pursuit_Vehicle_grows_with_creatures_and_vehicles_and_converts_the_second_time()
    {
        var game = Start();
        var it = Way(game, "Prowl, Stoic Strategist // Prowl, Pursuit Vehicle", "{2}{W}", "converted");
        Assert.Equal("2/3 White Artifact Creature Vehicle", Looks(game, it));
        Foe(game);
        Stone(game);
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Enter(game, "Sky Skiff");
        Assert.Equal((1, "3/4 White Artifact Creature Vehicle"), (Counters(game, it), Looks(game, it)));
        Turn(game, P1);
        Assert.Equal("White Artifact Vehicle", Looks(game, it));
        Come(game, Bear);
        Assert.Equal((2, "White Artifact Vehicle"), (Counters(game, it), Looks(game, it)));
        Come(game, Bear);
        Assert.Equal((3, "6/6 White Artifact Creature Robot"), (Counters(game, it), Looks(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Crimestopper_Sprite_taps_a_creature_and_stuns_it_for_evidence(bool collects)
    {
        var game = Start(new Do("Foe", collects ? null : "evidence"));
        var foe = Foe(game);
        var (dead, more) = (Grave(game, Creature("Ox", cost: "{5}")), Grave(game, Creature("Elk", cost: "{1}")));
        var it = Play(game, "Crimestopper Sprite", "{2}{U}");
        Assert.Equal(("2/2 Flying", true, collects ? 1 : 0), (Is(game, it), Tapped(game, foe), Counters(game, foe, "stun")));
        Assert.Equal(collects ? "Exile,Exile" : "Graveyard,Graveyard", Zones(game, dead, more));
        Turn(game, P1, Step.Untap);
        Assert.Equal((collects, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Fact]
    public void Crimestopper_Sprite_stuns_nothing_where_the_graveyard_has_too_little_evidence()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var dead = Grave(game, Creature("Ox", cost: "{5}"));
        Play(game, "Crimestopper Sprite", "{2}{U}");
        Assert.Equal((true, 0, Zone.Graveyard), (Tapped(game, foe), Counters(game, foe, "stun"), In(game, dead)));
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(1, 1, false)]
    public void Stoic_Farmer_fetches_a_Plains_onto_the_battlefield_if_an_opponent_has_more_lands(int mine, int theirs, bool lands)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Tire(game, Put(game, "Island"));
        for (var i = 0; i < theirs; i++) Put(game, "Island", P1);
        var cards = Deck(game, "Island Savannah Plains");
        var before = Shuffles(game);
        Play(game, "Stoic Farmer", "{3}{W}");
        Assert.Equal((lands ? Zone.Battlefield : Zone.Hand, "Library,Library", 1), (In(game, cards[2]), Zones(game, cards[0], cards[1]), Shuffles(game) - before));
        Assert.Equal((lands, "Plains"), (Tapped(game, cards[2]), Offer(game)));
    }

    [Fact]
    public void Stoic_Farmer_is_foretold()
    {
        var game = Start();
        var it = Held(game, "Stoic Farmer");
        As(game, it, "{2}", "foretell");
        Assert.Equal((Zone.Exile, false), (In(game, it), For(game, it, "{1}{W}", "foretold")));
        Turn(game, P0);
        As(game, it, "{1}{W}", "foretold");
        Assert.Equal("3/3", PT(game, it));
    }

    [Theory]
    [InlineData(0, 0, true, 0, 0)]
    [InlineData(0, 1, true, 1, 1)]
    [InlineData(0, 2, true, 2, 1)]
    [InlineData(0, 5, true, 2, 1)]
    [InlineData(0, 5, false, 0, 0)]
    public void Claim_Jumper_fetches_up_to_two_Plains_while_an_opponent_has_more_lands(int mine, int theirs, bool yes, int fetched, int shuffled)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < mine; i++) Tire(game, Put(game, "Island"));
        for (var i = 0; i < theirs; i++) Put(game, "Island", P1);
        var cards = Deck(game, "Savannah Plains Plains Island");
        var before = Shuffles(game);
        var it = Play(game, "Claim Jumper", "{2}{W}");
        Assert.Equal(("3/3 Vigilance", fetched, shuffled), (Is(game, it), cards.Count(x => In(game, x) == Zone.Battlefield && Tapped(game, x)), Shuffles(game) - before));
        Assert.Equal(Zone.Library, In(game, cards[3]));
    }

    [Fact]
    public void Bounty_of_the_Luxa_draws_and_makes_mana_by_turns()
    {
        var game = Start();
        var it = Play(game, "Bounty of the Luxa", "{2}{G}{U}");
        void Main(PlayerId whose)
        {
            Turn(game, whose);
            Settle(game);
        }
        Main(P1);
        Assert.Equal((0, 0), (Counters(game, it, "flood"), Hand(game)));
        Main(P0);
        Assert.Equal((1, 1, ""), (Counters(game, it, "flood"), Hand(game), Pooled(game)));
        Go(game, Step.Main2);
        Assert.Equal((1, 1), (Counters(game, it, "flood"), Hand(game)));
        Count(game, it, "flood", 1);
        Main(P0);
        Assert.Equal((0, 1, "UGC"), (Counters(game, it, "flood"), Hand(game), Pooled(game)));
        Pool(game, "");
        Main(P0);
        Assert.Equal((1, 2, ""), (Counters(game, it, "flood"), Hand(game), Pooled(game)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(2, true)]
    [InlineData(1, true)]
    public void Fblthp_Impossibly_Lost_draws_two_and_wins_with_an_empty_library(int library, bool wins)
    {
        var game = Start();
        var it = Play(game, "Fblthp, Impossibly Lost", "{1}{U}");
        Thin(game, library);
        Declare(game, it, Mine(game));
        Strike(game);
        Assert.Equal((Math.Min(2, library), wins, wins ? P0 : null), (Hand(game), game.State.Over, game.State.Winner));
        if (!wins) Assert.Equal((Zone.Library, 2), (In(game, it), Library(game)));
    }

    [Fact]
    public void Fblthp_Impossibly_Lost_waits_for_combat_damage_in_your_turn()
    {
        var game = Start();
        var (it, mine) = (Put(game, "Fblthp, Impossibly Lost"), Mine(game));
        Hit(game, mine, P1, 2, false);
        Hit(game, mine, P0, 2);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hand(game)));
        Turn(game, P1);
        Hit(game, mine, P1, 2);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Hand(game)));
        Turn(game, P0);
        Hit(game, mine, P1, 2);
        Assert.Equal((Zone.Library, 2), (In(game, it), Hand(game)));
    }

    [Theory]
    [InlineData("{U}", "", "")]
    [InlineData("{U}{R}", "1", "")]
    [InlineData("{W}{U}{B}{R}{G}", "1", "4/4 White Creature Angel")]
    public void Jenson_scries_for_multicolored_spells_and_gets_an_angel_for_all_colors(string cost, string scried, string made)
    {
        var game = Start();
        Play(game, "Jenson Carthalion, Druid Exile", "{G}{W}");
        Spell(game, cost, "Sorcery");
        Assert.Equal((scried, made), (Scried(game), Made(game)));
        if (made != "") Assert.Equal("Flying,Vigilance", Kw(game, Tokens(game).Single().Id));
    }

    [Fact]
    public void Jenson_makes_one_mana_of_each_color()
    {
        var game = Start();
        var it = Put(game, "Jenson Carthalion, Druid Exile");
        Pool(game, "{5}");
        game.TapsForManaByHand = [P0];
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal(("WUBRG", true), (Pooled(game), Tapped(game, it)));
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(4, 2)]
    public void Anax_makes_satyrs_as_nontoken_creatures_of_yours_die(int power, int satyrs)
    {
        var game = Start();
        var it = Play(game, "Anax, Hardened in the Forge", "{1}{R}{R}");
        Assert.Equal("2/3", PT(game, it));
        var (mine, foe) = (Mine(game, 2, 2), Foe(game, 5, 5));
        Count(game, mine, "+1/+1", power - 2);
        Dies(game, foe);
        Assert.Equal("", Made(game));
        Dies(game, mine);
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Red Creature Satyr", satyrs)), Made(game));
        var token = Tokens(game)[0].Id;
        var attacker = Foe(game);
        Dies(game, token);
        Assert.Equal(satyrs - 1, Tokens(game).Count);
        Mine(game, cost: "{R}{R}");
        Dies(game, it);
        Assert.Equal(satyrs + 1, Tokens(game).Count);
        Turn(game, P1);
        Declare(game, attacker);
        Assert.Equal("", Blocks(game, (Tokens(game)[0].Id, attacker)));
    }

    [Theory]
    [InlineData(0, true, 3, false)]
    [InlineData(2, false, 4, false)]
    [InlineData(2, true, 5, true)]
    public void Cyclonus_the_Saboteur_connives_and_converts_with_five_power(int counters, bool spell, int power, bool converts)
    {
        var game = Start(new Do("Junk"));
        var it = Play(game, "Cyclonus, the Saboteur // Cyclonus, Cybertronian Fighter", "{2}{U}{B}");
        Assert.Equal("2/5 Flying", Is(game, it));
        Count(game, it, "+1/+1", counters);
        if (spell) Junk(game);
        Declare(game, it);
        Strike(game);
        Assert.Equal(("1-1", converts ? "8/8 Blue Black Artifact Creature Vehicle" : $"{power}/{power + 3} Blue Black Artifact Creature Robot"), (Flow(game), Looks(game, it)));
        Turn(game, P1);
        Assert.Equal(converts ? "Blue Black Artifact Vehicle" : $"{power}/{power + 3} Blue Black Artifact Creature Robot", Looks(game, it));
    }

    [Fact]
    public void Cyclonus_Cybertronian_Fighter_converts_and_adds_a_beginning_phase()
    {
        var game = Start();
        var it = Way(game, "Cyclonus, the Saboteur // Cyclonus, Cybertronian Fighter", "{5}{U}{B}", "converted");
        Assert.Equal(("5/5 Blue Black Artifact Creature Vehicle", "Flying"), (Looks(game, it), Kw(game, it)));
        var mine = Mine(game);
        var before = game.Log.Count;
        game.PlayTurn(P0);
        var steps = game.Log.Skip(before).OfType<StepBegan>().Select(x => x.Step).ToList();
        Assert.Equal((2, 2, 2, 1), (steps.Count(x => x == Step.Untap), steps.Count(x => x == Step.Upkeep), steps.Count(x => x == Step.Draw), steps.Count(x => x == Step.BeginCombat)));
        Assert.Equal((13, "2/5 Blue Black Artifact Creature Robot", "UU", 2), (Life(game, P1), Looks(game, it), Turned(game, it, mine), Hand(game)));
        Assert.Equal(Step.Main2, steps[steps.LastIndexOf(Step.Draw) + 1]);
    }

    [Theory]
    [InlineData("Cleric,Rogue,Warrior", true)]
    [InlineData("Cleric,Rogue,Rogue", false)]
    public void Linvala_Shield_of_Sea_Gate_shuts_a_permanent_down_with_a_full_party(string party, bool shut)
    {
        var game = Start(new Do("Llanowar Elves"));
        var it = Play(game, "Linvala, Shield of Sea Gate", "{1}{W}{U}");
        Assert.Equal("3/3 Flying", Is(game, it));
        foreach (var type in party.Split(',')) Mine(game, type: type);
        var mine = Mine(game);
        var (elves, other) = (Put(game, "Llanowar Elves", P1), Foe(game));
        Put(game, "Plains", P1);
        Declare(game, mine);
        Assert.Equal(shut ? "" : "Llanowar Elves", Blocks(game, (elves, mine)));
        if (shut) Assert.Equal("Foe,Llanowar Elves", Offer(game));
        Turn(game, P1);
        Assert.Equal(shut ? "" : "G", TapsFor(game, elves));
        Assert.Equal(shut ? "Foe" : "Foe,Llanowar Elves", string.Join(",", Declare(game, elves, other).Split(',').Order()));
        Turn(game, P0);
        Assert.Equal("G", TapsFor(game, elves));
    }

    [Theory]
    [InlineData("hexproof", "Hexproof")]
    [InlineData("indestructible", "Indestructible")]
    public void Linvala_Shield_of_Sea_Gate_dies_to_shield_your_creatures(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var (it, mine, foe) = (Put(game, "Linvala, Shield of Sea Gate"), Mine(game), Foe(game));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, keyword, ""), (In(game, it), Kw(game, mine), Kw(game, foe)));
        Turn(game, P1);
        Assert.Equal("", Kw(game, mine));
    }

    [Theory]
    [InlineData("Cleric,Rogue,Wizard", "5/2", "6/3")]
    [InlineData("Cleric,Rogue,Warrior", "3/2", "4/3")]
    public void The_Destined_Warrior_strengthens_your_creatures_more_with_a_full_party(string party, string mine, string itself)
    {
        var game = Start();
        var it = Play(game, "The Destined Warrior", "{1}{W}{U}{B}");
        Assert.Equal("3/3 FirstStrike,Menace,Vigilance", Is(game, it));
        ObjectId[] members = [.. party.Split(',').Select(x => Mine(game, type: x))];
        var foe = Foe(game);
        Go(game, Step.BeginCombat);
        Assert.Equal((mine, itself, "2/2"), (PT(game, members[0]), PT(game, it), PT(game, foe)));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(("2/2", "3/3"), (PT(game, members[0]), PT(game, it)));
    }

    [Theory]
    [InlineData("Cleric", "{1}{G}")]
    [InlineData("Rogue", "{1}{G}")]
    [InlineData("Warrior", "{1}{G}")]
    [InlineData("Wizard", "{1}{G}")]
    [InlineData("Warrior Wizard", "{1}{G}")]
    [InlineData("Bear", "{2}{G}")]
    public void The_Destined_Warrior_makes_party_members_cheaper(string type, string cost)
    {
        var game = Start();
        Put(game, "The Destined Warrior");
        var card = Held(game, Body("Ox", type: type, cost: "{2}{G}"));
        foreach (var less in TooLittle(cost)) Assert.False(For(game, card, less), less);
        As(game, card, cost);
    }

    [Theory]
    [InlineData(2, 0, "TT", 17)]
    [InlineData(3, 1, "TT", 17)]
    [InlineData(12, 1, "TT", 17)]
    [InlineData(13, 1, "UU", 17)]
    [InlineData(33, 1, "UU", 8)]
    public void Betor_Kin_to_All_draws_untaps_and_halves_by_total_toughness(int toughness, int drawn, string turned, int life)
    {
        var game = Start();
        var it = Play(game, "Betor, Kin to All", "{2}{W}{B}{G}");
        Assert.Equal("5/7 Flying", Is(game, it));
        var mine = Mine(game, 1, toughness);
        Foe(game, 1, 40);
        Hit(game, mine, P1, 3);
        Tire(game, it, mine);
        Turn(game, P1, Step.End);
        Assert.Equal((0, 17), (Hand(game), Life(game, P1)));
        Turn(game, P0, Step.End);
        Assert.Equal((drawn, turned, life, 20), (Hand(game), Turned(game, it, mine), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(2, true, Zone.Battlefield)]
    [InlineData(3, true, Zone.Hand)]
    [InlineData(2, false, Zone.Library)]
    public void Guidelight_Pathmaker_finds_an_artifact(int value, bool yes, Zone zone)
    {
        var game = Start(new Do("Relic", yes: yes));
        var card = Deck(game, $"Ox:1 Relic:{value}:Artifact Elk:1")[1];
        var before = Shuffles(game);
        var it = Play(game, "Guidelight Pathmaker", "{4}{W}{U}");
        Assert.Equal((zone, yes ? 1 : 0, yes ? "Relic" : null), (In(game, card), Shuffles(game) - before, Offer(game)));
        Assert.Equal("Blue White Artifact Vehicle".Split(' ').Order(), Looks(game, it).Split(' ').Order());
        Assert.False(Offered(game, it));
        Mine(game);
        Pay(game, it);
        Assert.Equal("6/5 Vigilance", Is(game, it));
    }

    [Theory]
    [InlineData(3, 3, true, Zone.Battlefield)]
    [InlineData(4, 3, true, Zone.Hand)]
    [InlineData(3, 3, false, Zone.Hand)]
    [InlineData(3, 0, true, Zone.Library)]
    public void Bre_of_Clan_Stoutarm_casts_or_takes_the_next_nonland_card_after_life_was_gained(int value, int gained, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Bre of Clan Stoutarm", "{2}{R}{W}");
        var cards = Deck(game, $"Forest Plains Ox:{value} Elk:1");
        if (gained > 0)
        {
            Gain(game, 1);
            Gain(game, gained - 1);
        }
        Begin(game, Step.End);
        Assert.Equal((gained > 0 ? "Exile,Exile" : "Library,Library", zone, Zone.Library), (Zones(game, cards[0], cards[1]), In(game, cards[2]), In(game, cards[3])));
        Assert.Equal(20 + gained, Life(game));
    }

    [Fact]
    public void Bre_of_Clan_Stoutarm_lends_flying_and_lifelink()
    {
        var game = Start(new Do("Bre of Clan Stoutarm|Mine"));
        var it = Put(game, "Bre of Clan Stoutarm");
        var mine = Mine(game);
        Foe(game);
        Pay(game, it, "{1}{W}{T}");
        Assert.Equal(("2/2 Flying,Lifelink", "Mine"), (Is(game, mine), Offer(game)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, mine));
    }

    [Theory]
    [InlineData(6, "3/3", "4/3")]
    [InlineData(7, "9/9", "9/9")]
    public void Lord_of_the_Nazgul_makes_a_wraith_for_each_spell_and_nine_are_mighty(int wraiths, string token, string lord)
    {
        var game = Start();
        var it = Play(game, "Lord of the Nazgûl", "{3}{U}{B}");
        for (var i = 0; i < wraiths; i++) Mine(game, type: "Wraith");
        var (bear, foe) = (Mine(game), Foe(game, type: "Wraith"));
        Spell(game, "{1}", "Sorcery");
        var made = Tokens(game).Single().Id;
        Assert.Equal((lord, "2/2", "2/2"), (PT(game, it), PT(game, bear), PT(game, foe)));
        Assert.Equal((token, true, true), (PT(game, made), Has(game, made, "Menace"), Has(game, it, "Flying")));
        Count(game, made, "+1/+1", 1);
        Assert.Equal(wraiths == 7 ? "10/10" : "4/4", PT(game, made));
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Single(Tokens(game));
        Turn(game, P1);
        Assert.Equal(("4/4 Black Creature Wraith", "4/3"), (Looks(game, made), PT(game, it)));
    }

    [Fact]
    public void Lord_of_the_Nazgul_protects_wraiths_from_ring_bearers()
    {
        var game = Start(null, new Do("Foe"));
        var it = Put(game, "Lord of the Nazgûl");
        var bear = Mine(game, keywords: "Flying");
        var (foe, other) = (Foe(game, keywords: "Flying"), Foe(game, name: "Other", keywords: "Flying"));
        Turn(game, P1);
        As(game, "Birthday Escape", "{U}", by: P1);
        Turn(game, P0);
        Declare(game, it, bear);
        Assert.Equal("Other", Blocks(game, (foe, it), (other, it)));
        Turn(game, P0);
        game.Emit(new Untapped(bear));
        Declare(game, bear);
        Assert.Equal("Foe", Blocks(game, (foe, bear)));
    }

    [Theory]
    [InlineData("Foe", 1, 0)]
    [InlineData("Mine", 0, 1)]
    [InlineData("none", -1, 0)]
    public void Azog_destroys_a_creature_whose_controller_amasses_goblins(string wants, int army, int drawn)
    {
        var game = Start(new Do(wants, few: wants == "none"));
        var (mine, foe) = (Mine(game, 3, 2), Foe(game, 2, 2));
        Count(game, foe, "+1/+1", 1);
        Say(game, "", wants);
        Play(game, "Azog, Moria's Ruin", "{2}{B}");
        Assert.Equal((army == 0 ? Zone.Graveyard : Zone.Battlefield, army == 1 ? Zone.Graveyard : Zone.Battlefield, drawn), (In(game, mine), In(game, foe), Hand(game)));
        Assert.Equal((army == 0 ? "3/3 Black Creature Army Goblin" : "", army == 1 ? "3/3 Black Creature Army Goblin" : ""), (Made(game), Made(game, P1)));
        if (army >= 0) Assert.Equal(3, Counters(game, Tokens(game, new PlayerId(army)).Single().Id));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Wiretapping_draws_twice_in_your_draw_step_and_plays_its_card_with_nine_in_hand(int held, bool plays)
    {
        var game = Start(new Do("Ox"));
        var cards = Deck(game, "Elk:1 Cat:1 Ox:7 Dog:1 Rat:1 Forest");
        Play(game, "Wiretapping", "{4}{U}");
        Assert.Equal((Zone.Exile, true, "Cat,Dog,Elk,Rat"), (In(game, cards[2]), game.State.Object(cards[2]).FaceDown, Bottoms(game, 4)));
        for (var i = 0; i < held; i++) Junk(game);
        Draws(game, 1);
        Assert.Equal("1-0", Flow(game));
        game.MoveToZone(game.P0().Hand.Last(), Zone.Exile);
        Turn(game, P1, Step.Draw);
        Assert.Equal("1-0", Flow(game));
        Turn(game, P0, Step.Draw);
        Assert.Equal(("3-0", plays ? Zone.Battlefield : Zone.Exile), (Flow(game), In(game, cards[2])));
        Draws(game, 1);
        Assert.Equal("4-0", Flow(game));
    }

    [Theory]
    [InlineData(false, 1, "1/1")]
    [InlineData(true, 2, "2/1")]
    public void Skeletal_Swarming_makes_tapped_skeletons_more_if_a_creature_died(bool died, int made, string size)
    {
        var game = Start();
        Play(game, "Skeletal Swarming", "{3}{B}{G}");
        if (died) Dies(game, Foe(game));
        Begin(game, Step.End);
        var tokens = Tokens(game).Select(x => x.Id).ToArray();
        Assert.Equal((made, true), (tokens.Length, tokens.All(x => Tapped(game, x))));
        Assert.Equal((size + " Black Creature Skeleton", "Trample"), (Looks(game, tokens[0]), Kw(game, tokens[0])));
        var (bear, theirs) = (Mine(game), Foe(game, type: "Skeleton"));
        Assert.Equal((size, "2/2", "2/2"), (PT(game, tokens[0]), Is(game, bear), Is(game, theirs)));
        Turn(game, P1, Step.End);
        Assert.Equal(made, Tokens(game).Count);
        Turn(game, P0, Step.Untap);
        Assert.Equal(string.Join(",", tokens.Select(x => game.State.Object(x).Card.Name)), Declare(game));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Brasss_Tunnel_Grinder_trades_any_number_of_cards_for_one_more(int discarded)
    {
        var game = Start(new Do("Junk", few: true));
        for (var i = 0; i < discarded; i++) Junk(game);
        Junk(game, name: "Kept");
        Play(game, "Brass's Tunnel-Grinder // Tecutlan, the Searing Rift", "{2}{R}");
        Assert.Equal(($"{discarded + 1}-{discarded}", discarded + 2, true), (Flow(game), Hand(game), HandOf(game).Contains("Kept")));
    }

    [Fact]
    public void Brasss_Tunnel_Grinder_gathers_bore_counters_and_turns_into_a_cave()
    {
        var game = Start(new Do(few: true));
        var it = Put(game, "Brass's Tunnel-Grinder // Tecutlan, the Searing Rift");
        Settle(game);
        Turn(game, P0);
        Grave(game, Trick());
        Grave(game, Bear, P1);
        Begin(game, Step.End);
        Assert.Equal(0, Counters(game, it, "bore"));
        foreach (var counters in new[] { 1, 2, 0 })
        {
            Turn(game, P1);
            Grave(game, Bear);
            Begin(game, Step.End, P1);
            Turn(game, P0);
            Grave(game, "Forest");
            Begin(game, Step.End);
            Assert.Equal((counters, counters == 0 ? "Colorless Land Cave" : "Red Artifact"), (Counters(game, it, "bore"), Looks(game, it)));
        }
        Assert.Equal("R", TapsFor(game, it));
    }

    [Theory]
    [InlineData(true, "Creature", true)]
    [InlineData(true, "Sorcery", false)]
    [InlineData(false, "Creature", false)]
    public void Tecutlan_discovers_for_a_permanent_spell_paid_with_its_mana(bool taps, string type, bool discovers)
    {
        var game = Start();
        var it = Put(game, "Brass's Tunnel-Grinder // Tecutlan, the Searing Rift");
        Settle(game);
        game.Emit(new Transformed(it));
        var cards = Deck(game, "Forest Elk:3 Cat:2 Dog:1");
        if (!taps) Tire(game, it);
        As(game, Thing("Ox", "{1}{R}", type), taps ? "{1}" : "{1}{R}");
        Assert.Equal((taps || !taps, discovers ? "Library,Library,Battlefield,Library" : "Library,Library,Library,Library"), (Tapped(game, it), Zones(game, cards)));
    }

    [Theory]
    [InlineData(1, true, 20, false)]
    [InlineData(1, false, 17, true)]
    [InlineData(0, true, 17, true)]
    public void Mishras_War_Machine_burns_and_taps_unless_fed_a_card(int held, bool feeds, int life, bool tapped)
    {
        var game = Start(new Do(yes: feeds));
        var it = Play(game, "Mishra's War Machine", "{7}");
        Assert.Equal("5/5 Banding", Is(game, it));
        for (var i = 0; i < held; i++) Junk(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(20, Life(game));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, tapped, tapped ? held : 0), (Life(game), Tapped(game, it), Hand(game)));
    }

    [Fact]
    public void Wedding_Announcement_draws_or_invites_and_becomes_a_festivity()
    {
        var game = Start();
        var it = Play(game, "Wedding Announcement // Wedding Festivity", "{2}{W}");
        var (one, two) = (Mine(game), Mine(game));
        Declare(game, one, two);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal((1, 1, ""), (Counters(game, it, "invitation"), Hand(game), Made(game)));
        Turn(game, P1, Step.End);
        Turn(game, P0);
        Declare(game, one);
        Strike(game);
        Go(game, Step.End);
        Assert.Equal((2, 1, "1/1 White Creature Human", "2/2"), (Counters(game, it, "invitation"), Hand(game), Made(game), PT(game, one)));
        Turn(game, P0, Step.End);
        var foe = Foe(game);
        Assert.Equal((3, 1, "2/2 White Creature Human, 2/2 White Creature Human"), (Counters(game, it, "invitation"), Hand(game), Made(game)));
        Assert.Equal(("White Enchantment", "3/3", "2/2"), (Looks(game, it), PT(game, one), PT(game, foe)));
        Turn(game, P0, Step.End);
        Assert.Equal((3, 2), (Counters(game, it, "invitation"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Instant", "Mine", true, "")]
    [InlineData("Instant", "none", true, "Foe")]
    [InlineData("Creature", "Mine", false, "Foe,Other")]
    public void Lockjaw_slips_through_with_another_after_a_noncreature_spell(string type, string wants, bool grows, string blocks)
    {
        var game = Start(new Do(wants, few: true));
        var it = Play(game, "Lockjaw, Slobbering Teleporter", "{1}{U}");
        Assert.Equal("1/1 Vigilance", Is(game, it));
        Turn(game, P0);
        var mine = Mine(game);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Spell(game, "{1}", type);
        Say(game, "target", wants);
        Declare(game, it, mine);
        Assert.Equal((grows ? "2/2" : "1/1", blocks), (PT(game, it), Blocks(game, (foe, mine), (other, it))));
        if (type == "Creature") return;
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Declare(game, it, mine);
        Assert.Equal(("2/2", "Foe,Other"), (PT(game, it), Blocks(game, (foe, mine), (other, it))));
    }

    [Theory]
    [InlineData(false, false, 0)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 1)]
    [InlineData(true, true, 2)]
    public void Imoen_draws_for_the_initiative_and_again_for_a_completed_dungeon(bool initiative, bool completed, int drawn)
    {
        var game = Start();
        var it = Play(game, "Imoen, Mystic Trickster", "{2}{U}");
        Assert.Equal("2/3", Is(game, it));
        if (completed) game.Emit(new DungeonCompleted(P0));
        if (initiative) game.Emit(new TookInitiative(P0));
        Turn(game, P1, Step.End);
        Assert.Equal(0, Hand(game));
        Turn(game, P0, Step.End);
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("{R}", Zone.Battlefield)]
    [InlineData("{R}{2}", Zone.Graveyard)]
    public void Imoen_has_ward_two(string mana, Zone zone)
    {
        var game = Start(null, new Do("Imoen, Mystic Trickster"));
        var it = Put(game, "Imoen, Mystic Trickster");
        Pool(game, mana, P1);
        var bolt = Held(game, "Lightning Bolt", P1);
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<CastSpell>().Single(x => x.Card == bolt), P1);
        Settle(game);
        Assert.Equal((zone, Zone.Graveyard), (In(game, it), In(game, bolt)));
    }

    [Theory]
    [InlineData("Hammer of Nazahn", Zone.Battlefield)]
    [InlineData("Bonesplitter", Zone.Hand)]
    public void Nazahn_forges_his_hammer_or_takes_another_equipment(string wants, Zone zone)
    {
        var game = Start(new Do(wants));
        Top(game, "Bonesplitter");
        Top(game, "Hammer of Nazahn");
        Top(game, "Smuggler's Copter");
        var card = game.P0().Library.Single(x => game.State.Object(x).Card.Name == wants);
        var before = Shuffles(game);
        var it = Play(game, "Nazahn, Revered Bladesmith", "{4}{G}{W}");
        Assert.Equal((zone, 1, zone == Zone.Battlefield ? 0 : 1), (In(game, card), Shuffles(game) - before, Hand(game)));
        Assert.Contains("Bonesplitter,Hammer of Nazahn", Of(game).Asked.OfType<ChooseTargets>().Select(x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order())));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Nazahn_taps_a_creature_as_an_equipped_one_attacks(bool equipped, bool tapped)
    {
        var game = Start(new Do("Foe"));
        Put(game, "Nazahn, Revered Bladesmith");
        var (mine, home) = (Mine(game), Mine(game, name: "Home"));
        Wear(game, "Bonesplitter", equipped ? mine : home);
        var foe = Foe(game);
        Declare(game, mine);
        Assert.Equal(tapped, Tapped(game, foe));
        if (equipped) Assert.Equal("Foe", Offer(game));
    }

    [Theory]
    [InlineData("library")]
    [InlineData("hand")]
    [InlineData("neither")]
    public void Last_Light_of_Durins_Day_calls_a_dragon_with_the_sixth_Mountain(string where)
    {
        var game = Start(new Do("Dragon"));
        var it = Play(game, "Last Light of Durin's Day", "{1}{R}");
        var dragon = Body("Dragon", 5, 5, "Dragon", "{9}");
        var card = where == "library" ? Top(game, dragon) : where == "hand" ? Held(game, dragon) : default;
        Held(game, Thing("Dragon", "{1}", "Sorcery") with { Types = ["Kindred", "Sorcery"], Subtypes = ["Dragon"], Name = "Rite" });
        Put(game, "Forest");
        Enter(game, "Mountain", P1);
        PlayLand(game, "Mountain");
        for (var i = 0; i < 4; i++) Enter(game, "Mountain");
        Assert.Equal((5, Zone.Battlefield), (Counters(game, it, "quest"), In(game, it)));
        Enter(game, "Mountain");
        Assert.Equal((Zone.Graveyard, where == "neither" ? 0 : 1), (In(game, it), On(game, "Dragon")));
        Assert.Contains("Rite", HandOf(game));
    }

    [Fact]
    public void Last_Light_of_Durins_Day_cycles_for_a_Mountain()
    {
        var game = Start(new Do("Mountain"));
        var it = Held(game, "Last Light of Durin's Day");
        var land = Top(game, "Mountain");
        Pay(game, it, "{2}");
        Assert.Equal("Graveyard,Hand", Zones(game, it, land));
    }

    static CardDefinition Shrine(string name = "Shrine", string cost = "{1}{W}") => Thing(name, cost, "Enchantment") with { Subtypes = ["Shrine"] };

    [Theory]
    [InlineData("library", true, 1)]
    [InlineData("graveyard", true, 0)]
    [InlineData("library", false, 0)]
    public void Sanctum_of_All_brings_a_Shrine_each_upkeep(string where, bool yes, int shuffles)
    {
        var game = Start(new Do("Shrine", yes: yes, says: where));
        Play(game, "Sanctum of All", "{W}{U}{B}{R}{G}");
        var card = where == "library" ? Top(game, Shrine()) : Grave(game, Shrine());
        Charm(game, P1);
        var before = Shuffles(game);
        Turn(game, P1, Step.Upkeep);
        Assert.NotEqual(Zone.Battlefield, In(game, card));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(yes, In(game, card) == Zone.Battlefield);
        if (where == "library") Assert.Equal(shuffles, Shuffles(game) - before);
    }

    [Theory]
    [InlineData(3, 5)]
    [InlineData(4, 12)]
    public void Sanctum_of_All_doubles_the_triggers_of_other_Shrines_with_six(int more, int lost)
    {
        var game = Start(new Do(yes: false));
        Put(game, "Sanctum of All");
        Put(game, "Sanctum of Stone Fangs");
        for (var i = 0; i < more; i++) Put(game, Shrine("Shrine " + i), P0);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(1, Times(game, "search"));
        Go(game, Step.Main1);
        Assert.Equal($"{20 + lost}:{20 - lost}", Lives(game));
    }

    [Theory]
    [InlineData("library", "5/6", 1)]
    [InlineData("hand", "5/6", -1)]
    [InlineData("graveyard", "5/6", -1)]
    [InlineData("none", "4/4", -1)]
    public void Boonweaver_Giant_dons_an_aura_from_hand_graveyard_or_library(string where, string size, int shuffles)
    {
        var game = Start(new Do("Holy Strength", yes: where != "none"));
        var zone = where == "hand" ? Zone.Hand : where == "graveyard" ? Zone.Graveyard : Zone.Library;
        var aura = Put(game, "Holy Strength", P0, zone);
        Put(game, "Wild Growth", P0, zone);
        var before = Shuffles(game);
        var it = Play(game, "Boonweaver Giant", "{6}{W}");
        Assert.Equal((size, where == "none" ? null : it), (PT(game, it), game.State.Object(aura).AttachedTo));
        if (shuffles >= 0) Assert.Equal(shuffles, Shuffles(game) - before);
        Assert.Equal(0, On(game, "Wild Growth"));
    }

    [Theory]
    [InlineData(Zone.Library, Zone.Hand, true, 2)]
    [InlineData(Zone.Graveyard, Zone.Graveyard, true, 2)]
    [InlineData(Zone.Library, null, true, 1)]
    [InlineData(Zone.Library, Zone.Hand, false, 0)]
    public void Agency_Outfitter_finds_a_glass_and_a_cap(Zone glass, Zone? cap, bool yes, int found)
    {
        var game = Start(new Do("Magnifying Glass|Thinking Cap", yes: yes));
        Put(game, "Magnifying Glass", P0, glass);
        Put(game, "Magnifying Glass", P0, glass);
        if (cap is { } there) Put(game, "Thinking Cap", P0, there);
        var it = Play(game, "Agency Outfitter", "{4}{U}{U}");
        Assert.Equal(("4/3 Flying", found), (Is(game, it), On(game, "Magnifying Glass") + On(game, "Thinking Cap")));
        Assert.Equal(yes ? 1 : 0, On(game, "Magnifying Glass"));
    }

    [Theory]
    [InlineData(2, "Ox", Zone.Graveyard)]
    [InlineData(3, "Ox", Zone.Battlefield)]
    [InlineData(3, "Forest", Zone.Graveyard)]
    public void Malcolm_Alluring_Scoundrel_loots_and_casts_the_discarded_card_with_four_choruses(int before, string card, Zone zone)
    {
        var game = Start(new Do(card));
        var it = Play(game, "Malcolm, Alluring Scoundrel", "{1}{U}");
        Assert.Equal("2/1 Flash,Flying", Is(game, it));
        if (before > 0) Count(game, it, "chorus", before);
        var held = Held(game, card == "Ox" ? Creature("Ox", cost: "{8}") : Named(card));
        Top(game, "Plains");
        Declare(game, it);
        Strike(game);
        Assert.Equal((before + 1, "1-1", zone, "Plains"), (Counters(game, it, "chorus"), Flow(game), In(game, held), HandOf(game)));
    }

    [Fact]
    public void Fasting_gives_life_for_skipped_draws_and_ends_with_the_fifth_hunger()
    {
        var game = Start();
        var it = Play(game, "Fasting", "{W}");
        for (var i = 1; i < 5; i++)
        {
            Turn(game, P1, Step.Upkeep, Step.Draw);
            Turn(game, P0, Step.Upkeep, Step.Draw);
            Assert.Equal((i, 20 + 2 * i, 0), (Counters(game, it, "hunger"), Life(game), Hand(game)));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Go(game, Step.Draw);
        Assert.Equal((28, 1), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Fasting_is_destroyed_as_you_draw_a_card(bool step)
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Fasting");
        Draws(game, 1, P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        if (step) Turn(game, P0, Step.Upkeep, Step.Draw);
        else Draws(game, 1);
        Assert.Equal((Zone.Graveyard, 20, 1), (In(game, it), Life(game), Hand(game)));
    }

    [Theory]
    [InlineData(0, "Colorless Artifact Vehicle", "1", 0)]
    [InlineData(2, "Colorless Artifact Vehicle", "1", 0)]
    [InlineData(3, "5/5 Colorless Artifact Creature Phyrexian Vehicle", "1", 0)]
    [InlineData(5, "5/5 Colorless Artifact Creature Phyrexian Vehicle", "1", 0)]
    [InlineData(6, "5/5 Colorless Artifact Creature Phyrexian Vehicle", "", 1)]
    public void Weatherlight_Compleated_gathers_phyresis_as_your_creatures_die(int before, string looks, string scried, int drawn)
    {
        var game = Start();
        var it = Play(game, "Weatherlight Compleated", "{2}");
        Assert.Equal("Flying", Kw(game, it));
        if (before > 0) Count(game, it, "phyresis", before);
        Dies(game, Foe(game));
        Assert.Equal(before, Counters(game, it, "phyresis"));
        Dies(game, Mine(game));
        Assert.Equal((before + 1, looks, scried, drawn), (Counters(game, it, "phyresis"), Looks(game, it), Scried(game), Hand(game)));
    }

    [Theory]
    [InlineData(2, true, "R", 3)]
    [InlineData(3, true, "RR", 4)]
    [InlineData(3, false, "R", 4)]
    public void Firebender_Ascension_copies_an_attack_trigger_from_the_fourth_on(int before, bool yes, string mana, int counters)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Firebender Ascension", "{1}{R}");
        Assert.Equal("2/2 Red Creature Soldier", Made(game));
        Count(game, it, "quest", before);
        var token = Tokens(game).Single().Id;
        var mine = Mine(game);
        game.Emit(new SummoningSicknessCleared(P0));
        Combat(game, Step.BeginCombat, [token, mine]);
        Pool(game, "");
        Combat(game, Step.DeclareAttackers, [token, mine]);
        Assert.Equal((mana, counters), (Pooled(game), Counters(game, it, "quest")));
    }

    [Fact]
    public void Firebender_Ascension_lets_the_copy_have_a_new_target_and_ignores_the_triggers_of_others()
    {
        var game = Start(new Do("Foe"));
        var it = Put(game, "Firebender Ascension");
        Count(game, it, "quest", 3);
        Say(game, "new target", "Other");
        var heel = Put(game, "Goblin Heelcutter");
        var mine = Mine(game);
        Put(game, "Hellrider");
        var (foe, other, third) = (Foe(game), Foe(game, name: "Other"), Foe(game, name: "Third"));
        Declare(game, mine);
        Assert.Equal(3, Counters(game, it, "quest"));
        Turn(game, P0);
        game.Emit(new Untapped(mine));
        Then(game, "Foe", "Other");
        Declare(game, mine, heel);
        Assert.Equal((4, "Third"), (Counters(game, it, "quest"), Blocks(game, (foe, mine), (other, mine), (third, mine))));
    }

    [Fact]
    public void Evolved_Spinoderm_sheds_its_oil_and_is_sacrificed_with_the_last()
    {
        var game = Start();
        var it = Play(game, "Evolved Spinoderm", "{2}{G}{G}");
        Assert.Equal((4, "5/5 Hexproof"), (Counters(game, it, "oil"), Is(game, it)));
        Turn(game, P1, Step.Upkeep);
        foreach (var (left, keyword) in new[] { (3, "Hexproof"), (2, "Trample"), (1, "Trample") })
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((left, "5/5 " + keyword), (Counters(game, it, "oil"), Is(game, it)));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Regenerations_Restored_scries_and_gains_life_until_it_gives_an_extra_turn()
    {
        var game = Start();
        Say(game, "the one to resolve first", "Whenever one or more");
        var it = Play(game, "Regenerations Restored", "{W}{U}");
        Assert.Equal(12, Counters(game, it, "time"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((11, 21, "1", 0), (Counters(game, it, "time"), Life(game), Scried(game), game.ExtraTurns.Count));
        Count(game, it, "time", -10);
        Assert.Equal((1, 22, "1,1"), (Counters(game, it, "time"), Life(game), Scried(game)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 23, 1), (In(game, it), Life(game), game.ExtraTurns.Count));
        Assert.Equal(P0, game.ExtraTurns.Peek());
    }

    [Theory]
    [InlineData(0, 1, 0)]
    [InlineData(2, 3, 0)]
    [InlineData(3, 4, 1)]
    [InlineData(4, 4, 0)]
    public void Ayaras_Oathsworn_grows_to_four_counters_and_finds_a_card(int before, int after, int found)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Ayara's Oathsworn", "{1}{B}");
        Assert.Equal("2/2 Menace", Is(game, it));
        if (before > 0) Count(game, it, "+1/+1", before);
        Deck(game, "Ox:1 Relic:3:Artifact Elk:1");
        var shuffles = Shuffles(game);
        Declare(game, it);
        Strike(game);
        Assert.Equal((after, found, found == 1 ? "Relic" : ""), (Counters(game, it), Shuffles(game) - shuffles, HandOf(game)));
    }

    static ObjectId[] Lands(Game game, string name, int count, PlayerId? owner = null) => [.. Enumerable.Range(0, count).Select(_ => Put(game, name, owner))];

    /// <summary>The next coin comes up so.</summary>
    static void Toss(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next();
    }

    [Fact]
    public void Court_of_Locthwain_exiles_from_an_opponents_library_to_play_with_any_mana()
    {
        var game = Start();
        Play(game, "Court of Locthwain", "{2}{B}{B}");
        Assert.Equal(P0, game.State.Monarch);
        var cards = Deck(game, "Ox:1 Elk:1 Plains", P1);
        game.Emit(new ZoneMoved(cards[0], Zone.Library, Zone.Exile, P1));
        ObjectId Blue(string name) => Top(game, Creature(name, cost: "{1}{U}"), P1);
        var (two, one) = (Blue("Two"), Blue("One"));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Library, In(game, one));
        game.Emit(new BecameMonarch(P1));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(("Exile,Library", false, false, true), (Zones(game, one, two), For(game, one, ""), For(game, one, "{1}"), For(game, one, "{R}{R}")));
        Assert.False(For(game, cards[0], "{5}"));
        Turn(game, P1);
        Assert.False(CanCast(game, one, P1));
        game.Emit(new BecameMonarch(P0));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal((true, true), (For(game, one, ""), For(game, two, "")));
        Assert.False(For(game, cards[0], ""));
        As(game, one, "");
        Assert.Equal((P0, P1), (game.State.Object(one).Controller, game.State.Object(one).Owner));
        Assert.Equal((false, true), (For(game, two, ""), For(game, two, "{G}{G}")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal((false, true), (For(game, two, ""), For(game, two, "{G}{G}")));
    }

    [Fact]
    public void Dooms_Time_Platform_suspends_a_card_of_your_graveyard()
    {
        var game = Start(new Do("Ox"));
        Play(game, "Doom's Time Platform", "{4}");
        var mine = Mine(game);
        var ox = Grave(game, Creature("Ox", cost: "{8}"));
        Grave(game, "Forest");
        Grave(game, Bear, P1);
        Declare(game, mine);
        Assert.Equal((Zone.Exile, 2, "Ox"), (In(game, ox), Counters(game, ox, "time"), Offer(game)));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(2, Counters(game, ox, "time"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, ox), Counters(game, ox, "time")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, true), (In(game, ox), Has(game, ox, "Haste")));
    }

    [Theory]
    [InlineData("Rune", "Ox", "Elk")]
    [InlineData("none", "", "Rune")]
    public void Llanowar_Empath_scries_two_and_takes_a_creature_from_the_top(string bottom, string hand, string top)
    {
        var game = Start(new Do("Rune"));
        Say(game, "bottom", bottom);
        Deck(game, "Rune:1:Instant Ox:1 Elk:1");
        var it = Play(game, "Llanowar Empath", "{3}{G}");
        Assert.Equal(("2/2", "2", hand, top), (PT(game, it), Scried(game), HandOf(game), TopOf(game, 1)));
    }

    [Theory]
    [InlineData("Ox:3", true, Zone.Battlefield, "Elk")]
    [InlineData("Ox:3", false, Zone.Battlefield, "Elk")]
    [InlineData("Forest", true, Zone.Library, "Elk")]
    [InlineData("Forest", false, Zone.Library, "Forest")]
    public void Lurking_Predators_bring_a_creature_as_an_opponent_casts(string card, bool yes, Zone zone, string top)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Lurking Predators", "{4}{G}{G}");
        var id = Deck(game, card + " Elk:1")[0];
        Spell(game, "{1}");
        Assert.Equal(Zone.Library, In(game, id));
        Spell(game, "{1}", by: P1);
        Assert.Equal((zone, top), (In(game, id), TopOf(game, 1)));
        if (card == "Forest" && yes) Assert.Equal("Forest", game.State.Object(game.P0().Library[^1]).Card.Name);
    }

    [Theory]
    [InlineData("Forest", true, Zone.Battlefield, "")]
    [InlineData("Forest", false, Zone.Library, "1/1 Red Creature Goblin")]
    [InlineData("Ox:3", true, Zone.Library, "1/1 Red Creature Goblin")]
    public void Rulik_Mons_finds_a_land_or_a_goblin(string card, bool yes, Zone zone, string made)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Rulik Mons, Warren Chief", "{1}{R}{G}{G}");
        Assert.Equal("3/3 Menace", Is(game, it));
        var id = Deck(game, card)[0];
        Declare(game, it);
        Assert.Equal((zone, made), (In(game, id), Made(game)));
        if (zone == Zone.Battlefield) Assert.True(Tapped(game, id));
        else Assert.Equal(id, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Forest", true, Zone.Battlefield)]
    [InlineData("Forest", false, Zone.Hand)]
    [InlineData("Ox:3", true, Zone.Hand)]
    public void Fecund_Greenshell_finds_a_card_for_each_creature_tougher_than_strong(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var id = Deck(game, card + " Elk:1")[0];
        var it = Play(game, "Fecund Greenshell", "{3}{G}{G}");
        Assert.Equal(("4/6 Reach", zone, Zone.Battlefield == zone), (Is(game, it), In(game, id), zone == Zone.Battlefield && Tapped(game, id)));
        Come(game, Body("Even", 3, 3));
        Come(game, Body("Theirs", 1, 3), P1);
        Assert.Equal("Elk", TopOf(game, 1));
        Come(game, Body("Wall", 1, 3));
        Assert.Contains("Elk", HandOf(game));
    }

    [Fact]
    public void Fecund_Greenshell_strengthens_your_creatures_with_ten_lands()
    {
        var game = Start();
        var (it, mine, foe) = (Put(game, "Fecund Greenshell"), Mine(game), Foe(game));
        Lands(game, "Forest", 9);
        Assert.Equal(("4/6", "2/2"), (PT(game, it), PT(game, mine)));
        Lands(game, "Forest", 1);
        Assert.Equal(("6/8", "4/4", "2/2"), (PT(game, it), PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("Forest", true, Zone.Battlefield)]
    [InlineData("Forest", false, Zone.Library)]
    [InlineData("Ox:3", true, Zone.Library)]
    public void Mobile_Homestead_may_find_a_land_as_it_attacks(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Mobile Homestead", "{2}");
        var crew = Mine(game);
        Assert.False(Has(game, it, "Haste"));
        Mine(game, type: "Mount");
        Assert.True(Has(game, it, "Haste"));
        Pay(game, it);
        Assert.Equal("3/3", PT(game, it));
        var id = Deck(game, card)[0];
        Declare(game, it);
        Assert.Equal((zone, zone == Zone.Battlefield, 0), (In(game, id), Tapped(game, id), Hand(game)));
        if (zone == Zone.Library) Assert.Equal(id, game.P0().Library[0]);
    }

    [Theory]
    [InlineData("Forest", "", Zone.Hand)]
    [InlineData("Forest", "hand", Zone.Graveyard)]
    [InlineData("Ox:3", "", Zone.Graveyard)]
    [InlineData("Ox:3", "graveyard", Zone.Library)]
    public void Traveling_Botanist_sorts_the_top_card_as_it_is_tapped(string card, string no, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Traveling Botanist", "{1}{G}");
        var id = Deck(game, card)[0];
        if (no != "") Say(game, "into your " + no, "no");
        Declare(game, it);
        Assert.Equal((true, zone), (Tapped(game, it), In(game, id)));
    }

    [Fact]
    public void Countryside_Crusher_digs_through_lands_and_grows()
    {
        var game = Start();
        var it = Play(game, "Countryside Crusher", "{1}{R}{R}");
        var cards = Deck(game, "Forest Island Ox:1 Forest");
        Grave(game, "Forest", P1);
        Grave(game, Bear);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((0, Zone.Library), (Counters(game, it), In(game, cards[0])));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((2, "Graveyard,Graveyard,Library,Library", "Ox"), (Counters(game, it), Zones(game, cards), TopOf(game, 1)));
        Dies(game, Put(game, "Mountain"));
        Assert.Equal("6/6", PT(game, it));
    }

    [Theory]
    [InlineData("Ox:3", true, Zone.Battlefield)]
    [InlineData("Ox:3", false, Zone.Hand)]
    [InlineData("Ox:4", true, Zone.Hand)]
    [InlineData("Rune:1:Instant", true, Zone.Hand)]
    [InlineData("Forest", true, Zone.Battlefield)]
    public void Matter_Reshaper_leaves_the_top_card_behind(string card, bool yes, Zone zone)
    {
        var game = Start(new Do(yes: yes));
        var it = Held(game, "Matter Reshaper");
        Assert.False(For(game, it, "{W}{W}{W}"));
        As(game, it, "{3}");
        Assert.Equal("3/2 Colorless Creature Eldrazi", Looks(game, it));
        var id = Deck(game, card)[0];
        Dies(game, it);
        Assert.Equal((zone, false), (In(game, id), Tapped(game, id)));
    }

    [Theory]
    [InlineData("Ox", "Ox", "")]
    [InlineData("Forest,Forest", "Forest,Forest", "")]
    [InlineData("Forest,Forest,Ox", "", null)]
    [InlineData("", "", "")]
    public void Sin_copies_a_permanent_card_of_your_graveyard_and_more_after_lands(string dead, string copies, string left)
    {
        var game = Start();
        foreach (var name in dead.Split(',', StringSplitOptions.RemoveEmptyEntries)) Grave(game, name == "Ox" ? Creature("Ox") : Named(name));
        Grave(game, Trick());
        Grave(game, Creature("Theirs"), P1);
        var it = Play(game, "Sin, Spira's Punishment", "{4}{B}{G}{U}");
        Assert.Equal("7/7 Flying", Is(game, it));
        var made = string.Join(",", Tokens(game).Select(x => x.Card.Name).Order());
        Assert.Equal((made, true), (ExileOf(game), Tokens(game).All(x => x.Tapped)));
        if (left is null) Assert.Equal((1, "Trick"), (On(game, "Ox"), GraveOf(game).Split(',')[^1]));
        else Assert.Equal((copies, "Trick"), (made, GraveOf(game)));
        var gone = Tokens(game).Count;
        Grave(game, Creature("Elk"));
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal(1, On(game, "Elk"));
    }

    [Theory]
    [InlineData("Plains", "2/2 White Creature Ox")]
    [InlineData("Ox:3", "")]
    public void Bruse_Tarl_Roving_Rancher_finds_an_ox_or_a_spell(string card, string made)
    {
        var game = Start();
        var id = Deck(game, card + " Plains")[0];
        var it = Play(game, "Bruse Tarl, Roving Rancher", "{2}{R}{W}");
        Assert.Equal((Zone.Exile, made, made == ""), (In(game, id), Made(game), CanCast(game, id)));
        if (made != "") Assert.Equal((true, false), (Has(game, Tokens(game).Single().Id, "DoubleStrike"), Has(game, it, "DoubleStrike")));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(made == "", CanCast(game, id));
        var before = Tokens(game).Count;
        Declare(game, it);
        Assert.Equal(before + 1, Tokens(game).Count);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, id));
    }

    [Theory]
    [InlineData("Bonesplitter", 1, true, "4/1")]
    [InlineData("Bonesplitter", 2, true, "4/1")]
    [InlineData("Sol Ring", 1, true, "2/1")]
    [InlineData("Cranial Plating", 1, false, "2/1")]
    [InlineData("Bonesplitter", 0, false, "2/1")]
    public void Thieving_Skydiver_steals_an_artifact_and_wears_an_equipment(string artifact, int kick, bool steals, string size)
    {
        var game = Start(new Do(artifact));
        var loot = Put(game, artifact, P1);
        var it = As(game, "Thieving Skydiver", kick == 0 ? "{1}{U}" : $"{{{1 + kick}}}{{U}}");
        Assert.Equal((steals ? P0 : P1, size, true), (game.State.Object(loot).Controller, PT(game, it), Has(game, it, "Flying")));
        Turn(game, P1);
        Dies(game, it);
        Assert.Equal(steals ? P0 : P1, game.State.Object(loot).Controller);
    }

    [Fact]
    public void Nalfeshnee_copies_a_permanent_spell_from_exile_for_a_turn()
    {
        var game = Start();
        var it = Play(game, "Nalfeshnee", "{5}{R}");
        Assert.Equal("4/6 Flying", Is(game, it));
        var card = As(game, "Scorn Effigy", "{2}", "foretell");
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Empty(Tokens(game));
        Turn(game, P0);
        As(game, card, "", "foretold");
        var copy = Tokens(game).Single().Id;
        Assert.Equal(("Scorn Effigy", true, false), (game.State.Object(copy).Card.Name, Has(game, copy, "Haste"), Has(game, card, "Haste")));
        Begin(game, Step.End);
        Assert.Equal((0, Zone.Battlefield), (Tokens(game).Count, In(game, card)));
    }

    [Fact]
    public void Nalfeshnee_copies_an_instant_from_exile_with_a_new_target()
    {
        var game = Start();
        Put(game, "Nalfeshnee");
        var (foe, other) = (Foe(game, 2, 4), Foe(game, 2, 4, "Other"));
        var card = As(game, "Demon Bolt", "{2}", "foretell");
        Turn(game, P0);
        Then(game, "Foe", "Other");
        As(game, card, "{R}", "foretold");
        Assert.Equal("Graveyard,Graveyard,Graveyard", Zones(game, foe, other, card));
    }

    [Fact]
    public void Azure_Beastbinder_takes_abilities_and_size_until_your_next_turn()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Azure Beastbinder", "{1}{U}");
        Assert.Equal("1/3 Vigilance", Is(game, it));
        var (foe, small) = (Foe(game, 5, 5, keywords: "Flying Trample"), Foe(game, 1, 1, "Small"));
        Foe(game, 2, 2, "Two");
        Count(game, foe, "+1/+1", 1);
        Declare(game, it);
        Assert.Equal(("3/3", "Foe,Small,Two"), (Is(game, foe), Offer(game)));
        Turn(game, P1);
        Assert.Equal("3/3", Is(game, foe));
        Turn(game, P0);
        Assert.Equal("6/6 Flying,Trample", Is(game, foe));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "")]
    [InlineData(1, "none")]
    public void Azure_Beastbinder_cannot_be_blocked_by_power_two(int power, string wants)
    {
        var game = Start(new Do(wants, few: wants == "none"));
        var it = Put(game, "Azure Beastbinder");
        var myr = Put(game, "Sol Ring", P1);
        var foe = Foe(game, power, 4);
        Tire(game, Foe(game, 3, 3, "Third"));
        Say(game, "", wants == "none" ? "none" : "Sol Ring");
        Declare(game, it);
        Assert.Equal((power == 1 ? "Foe" : "", wants == "none" ? "C" : ""), (Blocks(game, (foe, it)), TapsFor(game, myr)));
        Assert.DoesNotContain("Creature", Looks(game, myr));
    }

    [Theory]
    [InlineData("Ox", true)]
    [InlineData("Carnage Tyrant", false)]
    public void Delay_counters_a_spell_into_suspension(string name, bool countered)
    {
        var game = Start(new Do(name));
        Turn(game, P1);
        var card = name == "Ox" ? Held(game, Creature("Ox", cost: "{4}{G}{G}"), P1) : Held(game, name, P1);
        As(game, card, "{4}{G}{G}", by: P1, settle: false);
        var it = Play(game, "Delay", "{1}{U}");
        Assert.Equal((Zone.Graveyard, countered ? Zone.Exile : Zone.Battlefield, countered ? 3 : 0), (In(game, it), In(game, card), Counters(game, card, "time")));
        if (!countered) return;
        Turn(game, P0, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Exile, 1), (In(game, card), Counters(game, card, "time")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((Zone.Battlefield, P1, true), (In(game, card), game.State.Object(card).Controller, Has(game, card, "Haste")));
    }

    [Theory]
    [InlineData("Elk:7", true, true, Zone.Graveyard, Zone.Battlefield)]
    [InlineData("Elk:7", true, false, Zone.Graveyard, Zone.Library)]
    [InlineData("Elk:7", false, true, Zone.Battlefield, Zone.Library)]
    [InlineData("Rune:1:Instant", true, true, Zone.Battlefield, Zone.Library)]
    public void Swindlers_Scheme_swaps_a_spell_for_the_top_card_of_its_type(string top, bool reveals, bool casts, Zone spell, Zone card)
    {
        var game = Start(new Do(yes: reveals), new Do(yes: casts));
        Play(game, "Swindler's Scheme", "{2}{U}");
        var id = Deck(game, top)[0];
        var mine = As(game, Creature("Mine"), "{1}{G}");
        Turn(game, P1);
        var ox = As(game, Creature("Ox"), "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, spell, card), (In(game, mine), In(game, ox), In(game, id)));
        if (card == Zone.Battlefield) Assert.Equal((P1, P0), (game.State.Object(id).Controller, game.State.Object(id).Owner));
    }

    [Fact]
    public void Swindlers_Scheme_leaves_spells_from_elsewhere_alone()
    {
        var game = Start();
        Put(game, "Swindler's Scheme");
        Deck(game, "Rune:1:Instant");
        var card = Grave(game, "Think Twice", P1);
        As(game, card, "{2}{U}", "with flashback", P1);
        Assert.Equal((1, 0), (Hand(game, P1), Times(game, "")));
    }

    [Theory]
    [InlineData("Forest", 1)]
    [InlineData("Delver of Secrets // Insectile Aberration", 1)]
    [InlineData("Lightning Bolt", 0)]
    public void Invasion_of_Pyrulea_scries_three_and_draws_a_land_or_double_faced_card(string top, int drawn)
    {
        var game = Start();
        Top(game, top);
        Say(game, "bottom", "none");
        Play(game, "Invasion of Pyrulea // Gargantuan Slabhorn", "{G}{U}");
        Assert.Equal(("3", drawn, drawn == 1 ? top : ""), (Scried(game), Hand(game), HandOf(game)));
    }

    [Fact]
    public void Gargantuan_Slabhorn_shares_trample_and_ward_with_transformed_permanents()
    {
        var game = Start(null, new Do("Insectile Aberration|Insectile Aberration // Delver of Secrets"));
        var it = Put(game, "Invasion of Pyrulea // Gargantuan Slabhorn");
        Settle(game);
        var (delver, other, theirs) = (Put(game, "Delver of Secrets // Insectile Aberration"), Put(game, "Delver of Secrets // Insectile Aberration"), Put(game, "Delver of Secrets // Insectile Aberration", P1));
        game.Emit(new Transformed(delver));
        game.Emit(new Transformed(theirs));
        Count(game, it, "defense", -Counters(game, it, "defense"));
        Assert.Equal("4/4 Trample", Is(game, it));
        Assert.Equal((true, false, false), (Has(game, delver, "Trample"), Has(game, other, "Trample"), Has(game, theirs, "Trample")));
        foreach (var (target, name) in new[] { (delver, "Insectile Aberration"), (it, "Gargantuan Slabhorn") })
        {
            Say(game, "", name, P1);
            var bolt = As(game, "Lightning Bolt", "{R}", by: P1);
            Assert.Equal((Zone.Battlefield, 0, Zone.Graveyard), (In(game, target), Damage(game, target), In(game, bolt)));
        }
    }

    [Theory]
    [InlineData(7, 2, 2, "U")]
    [InlineData(6, 1, 1, "T")]
    public void Tifa_untaps_and_fights_again_when_a_creature_of_seven_power_hits(int power, int combats, int hits, string turned)
    {
        var game = Start();
        game.ChangeLife(P1, 30, "test");
        var it = Play(game, "Tifa, Martial Artist", "{1}{R}{G}{W}");
        var (mine, tired) = (Mine(game, power, 7), Mine(game));
        Tire(game, it);

        Of(game).Rest.Attacking = [mine];
        var before = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal((combats, 50 - hits * power), (game.Log.Skip(before).Count(x => x is StepBegan { Step: Step.BeginCombat }), Life(game, P1)));
        Assert.Equal(turned, Turned(game, mine));
    }

    [Fact]
    public void Tifa_has_melee()
    {
        var game = Start();
        var it = Put(game, "Tifa, Martial Artist");
        Declare(game, it);
        Assert.Equal("5/5", PT(game, it));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, it));
    }

    [Theory]
    [InlineData(2, false, 1)]
    [InlineData(1, false, 0)]
    [InlineData(2, true, 0)]
    public void Firemane_Commando_rewards_another_player_who_attacks_elsewhere(int attackers, bool you, int drawn)
    {
        var game = Start();
        var it = Play(game, "Firemane Commando", "{3}{W}");
        Assert.Equal("4/3 Flying", Is(game, it));
        var jace = Put(game, "Jace Beleren");
        ObjectId[] foes = [.. Enumerable.Range(0, attackers).Select(_ => Foe(game))];
        Turn(game, P1);
        game.Emit(new StepBegan(Step.DeclareAttackers, P1));
        game.Emit(new AttackersDeclared(P1, [.. foes], foes.ToImmutableDictionary(x => x, x => you && x == foes[0] ? TargetRef.Of(P0) : TargetRef.Of(jace))));
        Settle(game);
        Assert.Equal((0, drawn), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public void Firemane_Commando_draws_when_you_attack_with_two(int attackers, int drawn)
    {
        var game = Start();
        Put(game, "Firemane Commando");
        Declare(game, [.. Enumerable.Range(0, attackers).Select(_ => Mine(game))]);
        Assert.Equal((drawn, 0), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData(5, true, "2/2", 17)]
    [InlineData(5, false, "2/2", 20)]
    [InlineData(2, true, "", 17)]
    public void Ringwraiths_wither_a_creature_and_hurt_the_controller_of_a_legend(int size, bool legend, string after, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Put(game, Creature("Foe", size, size) with { Supertypes = [.. legend ? new[] { "Legendary" } : []] }, P1);
        Mine(game);
        var it = Play(game, "Ringwraiths", "{4}{B}{B}");
        Assert.Equal(("5/5", $"20:{life}", "Foe"), (PT(game, it), Lives(game), Offer(game)));
        if (after == "") Assert.Equal(Zone.Graveyard, In(game, foe));
        else Assert.Equal(after, PT(game, foe));
        Turn(game, P1);
        if (after != "") Assert.Equal("5/5", PT(game, foe));
        Dies(game, it);
        As(game, "Birthday Escape", "{U}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        Turn(game, P0);
        As(game, "Birthday Escape", "{U}");
        Assert.Equal(Zone.Hand, In(game, it));
    }

    [Theory]
    [InlineData("Island", 1, true)]
    [InlineData("Island", 2, false)]
    [InlineData("Snow-Covered Island", 2, true)]
    [InlineData("Snow-Covered Island", 3, false)]
    public void Snowfall_helps_an_Island_pay_cumulative_upkeep(string land, int age, bool survives)
    {
        var game = Start();
        var it = Play(game, "Snowfall", "{2}{U}");
        Count(game, it, "age", age);
        Put(game, land);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(survives, In(game, it) == Zone.Battlefield);
    }

    [Theory]
    [InlineData("Island", 2)]
    [InlineData("Snow-Covered Island", 3)]
    public void Snowfall_mana_pays_for_no_spell(string land, int pool)
    {
        var game = Start();
        Put(game, "Snowfall");
        var island = Put(game, land, P1);
        Turn(game, P1);
        var (one, two) = (Held(game, Trick("{1}"), P1), Held(game, Trick("{2}"), P1));
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().Single(x => x.Source == island), P1);
        game.TapsForManaByHand = [];
        game.Emit(new PriorityGiven(P1));
        var castable = game.LegalActions(P1).OfType<CastSpell>().Select(x => x.Card).ToList();
        Assert.Equal((pool, true, false), (game.P1().Pool.Total + game.P1().Restricted.Sum(x => x.Amount), castable.Contains(one), castable.Contains(two)));
    }

    [Fact]
    public void Prowling_Geistcatcher_keeps_your_sacrifices_and_gives_them_back()
    {
        var game = Start();
        var it = Play(game, "Prowling Geistcatcher", "{3}{B}");
        var (mine, stone, foe) = (Mine(game), Stone(game), Foe(game));
        As(game, "Raise the Alarm", "{1}{W}");
        var token = Tokens(game)[0].Id;
        foreach (var id in new[] { mine, stone, token }) game.Sacrifice(P0, id);
        game.Sacrifice(P1, foe);
        Settle(game);
        Assert.Equal(("3/5", "Exile,Graveyard,Graveyard"), (PT(game, it), Zones(game, mine, stone, foe)));
        Dies(game, it);
        Assert.Equal(("Battlefield,Graveyard,Graveyard", P0), (Zones(game, mine, stone, foe), game.State.Object(mine).Controller));
    }

    [Fact]
    public void Prowling_Geistcatcher_returns_what_you_do_not_own_under_your_control()
    {
        var game = Start();
        var (it, foe) = (Put(game, "Prowling Geistcatcher"), Foe(game));
        game.Emit(new ControlChanged(foe, P0));
        game.Sacrifice(P0, foe);
        Settle(game);
        Assert.Equal((Zone.Exile, 0), (In(game, foe), Counters(game, it)));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P0, P1), (In(game, foe), game.State.Object(foe).Controller, game.State.Object(foe).Owner));
    }

    [Theory]
    [InlineData("hand", true, 23)]
    [InlineData("hand", false, 20)]
    [InlineData("battlefield", false, 23)]
    [InlineData("both", true, 23)]
    [InlineData("none", true, 20)]
    public void Armored_Kincaller_gains_three_life_for_a_dinosaur_shown_or_controlled(string where, bool yes, int life)
    {
        var game = Start(new Do("Rex", yes: yes));
        if (where is "hand" or "both") Held(game, Creature("Rex", type: "Dinosaur"));
        if (where is "battlefield" or "both") Mine(game, type: "Dinosaur");
        Foe(game, type: "Dinosaur");
        Held(game, Bear);
        var it = Play(game, "Armored Kincaller", "{2}{G}");
        Assert.Equal(("3/3", life), (PT(game, it), Life(game)));
        Assert.Equal(where is "hand" or "both" ? 2 : 1, Hand(game));
    }

    [Theory]
    [InlineData(true, true, "7/7", true)]
    [InlineData(false, true, "6/6", false)]
    [InlineData(true, false, "6/6", false)]
    public void Desecration_Demon_may_be_bought_off_at_each_combat(bool pays, bool has, string size, bool tapped)
    {
        var game = Start(null, new Do(yes: pays));
        var it = Play(game, "Desecration Demon", "{2}{B}{B}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var mine = Mine(game);
        if (has) for (var i = 0; i < 3; i++) Foe(game);
        Go(game, Step.BeginCombat);
        Assert.Equal((size, tapped, Zone.Battlefield), (PT(game, it), Tapped(game, it), In(game, mine)));
        Assert.Equal(has ? pays ? 2 : 3 : 0, On(game, "Foe", P1));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal(has ? pays ? 1 : 3 : 0, On(game, "Foe", P1));
    }

    [Theory]
    [InlineData("Balthier and Fran", 3, true, 2)]
    [InlineData("Balthier and Fran", 3, false, 1)]
    [InlineData("Balthier and Fran", 2, true, 1)]
    [InlineData("Mine", 3, true, 1)]
    public void Balthier_and_Fran_pay_for_another_combat_when_their_vehicle_attacks(string crew, int lands, bool pays, int combats)
    {
        var game = Start(new Do(crew, yes: pays));
        var it = Play(game, "Balthier and Fran", "{1}{R}{G}");
        var ship = Put(game, "Sky Skiff");
        Mine(game);
        Put(game, "Mountain");
        Lands(game, "Forest", lands - 1);
        Assert.Equal(("4/3 Reach", "Flying,Reach,Vigilance"), (Is(game, it), Kw(game, ship)));
        Of(game).Acts = (state, x) => state.Step == Step.Main1 && !Now(game, ship).IsCreature && state.StackIsEmpty && x is ActivateAbility use && use.Source == ship;
        Of(game).Rest.Attacking = [ship];
        var before = game.Log.Count;
        game.PlayTurn(P0);
        Assert.Equal((combats, 20 - 3 * combats), (game.Log.Skip(before).Count(x => x is StepBegan { Step: Step.BeginCombat }), Life(game, P1)));
    }

    [Fact]
    public void Scavengers_Talent_makes_food_once_a_turn_mills_and_reanimates()
    {
        var game = Start(new Do("P1|Stone|Food|Ox", yes: true));
        var it = Play(game, "Scavenger's Talent", "{B}");
        Dies(game, Foe(game));
        Assert.Empty(Tokens(game));
        Dies(game, Mine(game));
        Dies(game, Mine(game));
        Assert.Equal((1, "Colorless Artifact Food"), (Tokens(game).Count, Made(game)));
        Turn(game, P1);
        Dies(game, Mine(game));
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P0);
        game.Sacrifice(P0, Stone(game));
        Settle(game);
        Assert.Equal(40, Library(game, P1));
        Pay(game, it, "{1}{B}");
        game.Sacrifice(P0, Stone(game));
        Settle(game);
        Assert.Equal((38, 2), (Library(game, P1), game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name == "Stone")));
        Pay(game, it, "{2}{B}");
        var ox = Grave(game, Creature("Ox"));
        Stone(game);
        Put(game, "Forest");
        Begin(game, Step.End);
        Assert.Equal((Zone.Battlefield, 1, 0, 8, Zone.Battlefield), (In(game, ox), Counters(game, ox, "finality"), On(game, "Stone") + Tokens(game).Count, 40 - Library(game, P1), In(game, it)));
        Dies(game, ox);
        Assert.Equal(Zone.Exile, In(game, ox));
    }

    [Fact]
    public void Scavengers_Talent_returns_nothing_for_fewer_than_three_permanents()
    {
        var game = Start();
        var it = Put(game, "Scavenger's Talent");
        Pay(game, it, "{1}{B}");
        Pay(game, it, "{2}{B}");
        var ox = Grave(game, Creature("Ox"));
        Stone(game);
        Stone(game);
        Put(game, "Forest");
        Begin(game, Step.End);
        Assert.Equal((Zone.Graveyard, 2), (In(game, ox), On(game, "Stone")));
    }

    [Theory]
    [InlineData(1, true, Zone.Hand)]
    [InlineData(1, false, Zone.Graveyard)]
    [InlineData(0, true, Zone.Graveyard)]
    public void Toph_Hardheaded_Teacher_trades_a_card_for_a_spell_in_the_graveyard(int held, bool yes, Zone zone)
    {
        var game = Start(new Do("Trick|Junk", yes: yes));
        for (var i = 0; i < held; i++) Held(game, Creature("Junk"));
        var spell = Grave(game, Trick());
        Grave(game, Bear);
        var it = Play(game, "Toph, Hardheaded Teacher", "{2}{R}{G}");
        Assert.Equal(("3/4", zone, held == 1 && yes ? 1 : 0), (PT(game, it), In(game, spell), game.Log.OfType<Discarded>().Count()));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("Lesson", 2)]
    public void Toph_Hardheaded_Teacher_earthbends_for_each_spell(string subtype, int counters)
    {
        var game = Start(new Do("Forest"));
        Put(game, "Toph, Hardheaded Teacher");
        var land = Put(game, "Forest");
        As(game, Trick() with { Subtypes = [.. subtype.Split(' ', StringSplitOptions.RemoveEmptyEntries)] }, "{1}");
        Assert.Equal((counters, $"{counters}/{counters} Haste"), (Counters(game, land), Is(game, land)));
        Assert.Contains("Land", Looks(game, land));
        Dies(game, land);
        Assert.Equal((Zone.Battlefield, true, 0), (In(game, land), Tapped(game, land), Counters(game, land)));
    }

    [Theory]
    [InlineData(4, true, true)]
    [InlineData(3, true, false)]
    [InlineData(4, false, false)]
    public void Purgatory_holds_your_dead_and_sells_one_back_each_upkeep(int lands, bool yes, bool returns)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Play(game, "Purgatory", "{2}{W}{B}");
        var (ox, elk, foe) = (Mine(game, name: "Ox"), Mine(game, name: "Elk"), Foe(game));
        foreach (var id in new[] { ox, elk, foe }) Dies(game, id);
        Dies(game, Stone(game));
        Grave(game, Creature("Milled"));
        Settle(game);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, ox, elk, foe));
        Assert.Equal("Milled,Stone", GraveOf(game));
        Lands(game, "Forest", lands);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Exile, In(game, ox));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((returns ? Zone.Battlefield : Zone.Exile, Zone.Exile, returns ? 18 : 20), (In(game, ox), In(game, elk), Life(game)));
    }

    [Theory]
    [InlineData(2, true, "", "TT")]
    [InlineData(2, false, "Foe", "UU")]
    [InlineData(1, true, "Foe", "U")]
    public void Tidal_Terror_taps_two_others_to_slip_through(int others, bool yes, string blocks, string turned)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Tidal Terror", "{4}{U}{U}");
        ObjectId[] mine = [.. Enumerable.Range(0, others).Select(_ => Mine(game))];
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal(("5/6", turned, blocks), (PT(game, it), Turned(game, mine), Blocks(game, (foe, it))));
    }

    [Fact]
    public void Tidal_Terror_cycles_for_an_Island()
    {
        var game = Start();
        var it = Held(game, "Tidal Terror");
        var cards = Deck(game, "Forest Island");
        Pay(game, it, "{2}");
        Assert.Equal("Graveyard,Library,Hand", Zones(game, it, cards[0], cards[1]));
    }

    [Theory]
    [InlineData(true, true, "1-0")]
    [InlineData(false, true, "1-1")]
    [InlineData(false, false, "0-0")]
    public void Moon_Circuit_Hacker_keeps_the_card_in_the_turn_it_entered(bool fresh, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Moon-Circuit Hacker", "{1}{U}");
        if (!fresh) Turn(game, P0);
        Declare(game, it);
        Strike(game);
        Assert.Equal((18, flow), (Life(game, P1), Flow(game)));
    }

    [Fact]
    public void Moon_Circuit_Hacker_comes_by_ninjutsu()
    {
        var game = Start(new Do("Mine"));
        var it = Held(game, "Moon-Circuit Hacker");
        var mine = Mine(game);
        Declare(game, mine);
        Blocks(game);
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Hand, Zone.Battlefield, true, true), (In(game, mine), In(game, it), Tapped(game, it), game.State.Object(it).Attacking));
        Strike(game);
        Assert.Equal((18, "1-0"), (Life(game, P1), Flow(game)));
    }

    [Theory]
    [InlineData("Stone", true, true)]
    [InlineData("Home", true, true)]
    [InlineData("Stone", false, false)]
    [InlineData("none", true, false)]
    public void Gut_turns_an_artifact_or_creature_into_an_attacking_skeleton(string fodder, bool yes, bool made)
    {
        var game = Start(new Do("Stone|Home", yes: yes));
        var it = Play(game, "Gut, True Soul Zealot", "{2}{R}");
        if (fodder == "Stone") Stone(game);
        if (fodder == "Home") Mine(game, name: "Home");
        Put(game, "Forest");
        Assert.StartsWith("Gut, True Soul Zealot", Declare(game, it));
        Assert.Equal(made ? "4/1 Black Creature Skeleton" : "", Made(game));
        if (!made) return;
        var token = Tokens(game).Single();
        Assert.Equal((true, true, true, 0), (token.Tapped, token.Attacking, Has(game, token.Id, "Menace"), On(game, fodder)));
        Strike(game);
        Assert.Equal(14, Life(game, P1));
    }

    [Fact]
    public void Spaghetti_Junction_makes_cars_counts_traffic_and_wakes_Atlantakul()
    {
        var game = Start();
        var it = PlayLand(game, "Spaghetti Junction");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}");
        var car = Tokens(game).Single().Id;
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, car));
        Mine(game, 1, 1);
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, car);
        Assert.Equal("3/2 Colorless Artifact Creature Vehicle", Looks(game, car));
        Count(game, it, "traffic", 6);
        Declare(game, car);
        Assert.Equal((7, Zone.Battlefield), (Counters(game, it, "traffic"), In(game, it)));
        Count(game, it, "traffic", 1);
        Assert.Equal(Zone.Graveyard, In(game, it));
        var giant = Tokens(game).Single(x => x.Id != car);
        Assert.Equal(("Atlantakul", "20/20 Colorless Creature Eldrazi", "Legendary"), (giant.Card.Name, Looks(game, giant.Id), Now(game, giant.Id).Supertypes.Single()));
        Lands(game, "Plains", 3, P1);
        game.Emit(new SummoningSicknessCleared(P0));
        Turn(game, P0);
        Declare(game, giant.Id);
        Assert.Equal(1, On(game, "Plains", P1));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Tenured_Tethermage_turns_a_land_into_heartwood_and_artifacts_into_counters(bool yes, int tokens)
    {
        var game = Start(new Do(yes: yes));
        var land = Tire1(game, Put(game, "Wastes"));
        var it = Play(game, "Tenured Tethermage", "{1}{R}{G}");
        Assert.Equal((yes ? Zone.Graveyard : Zone.Battlefield, tokens, tokens, "1/1"), (In(game, land), Tokens(game).Count, Tokens(game).Count(x => x.Tapped), PT(game, it)));
        if (!yes) return;
        var wood = Tokens(game)[0].Id;
        Assert.Equal(("Red Green Artifact", "Heartwood", "GR"), (Looks(game, wood).Replace("Green Red", "Red Green").Replace(" Heartwood", ""), game.State.Object(wood).Card.Name, TapsFor(game, wood)));
        Tire(game, wood);
        Assert.False(Offered(game, it));
        var stone = Stone(game);
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(wood));
        Pay(game, it);
        Assert.Equal(("3/3", "TT", false), (PT(game, it), Turned(game, wood, stone), Offered(game, it)));
    }

    static ObjectId Tire1(Game game, ObjectId id)
    {
        Tire(game, id);
        return id;
    }

    [Fact]
    public void Animation_Module_makes_a_servo_for_counters_on_each_permanent()
    {
        var game = Start();
        var it = Play(game, "Animation Module", "{1}");
        var (mine, foe) = (Mine(game), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Assert.Empty(Tokens(game));
        var lands = Lands(game, "Forest", 2);
        Pool(game, "");
        Count(game, foe, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        Assert.Equal((0, "UU"), (Tokens(game).Count, Turned(game, lands)));
        Count(game, mine, "+1/+1", 3);
        Assert.Equal(("1/1 Colorless Artifact Creature Servo", 1), (Made(game), lands.Count(x => Tapped(game, x))));
        Say(game, "{1}", "no");
        Count(game, mine, "+1/+1", 1);
        Assert.Single(Tokens(game));
    }

    [Theory]
    [InlineData("Mine", "charge", 1, 2, 0)]
    [InlineData("Mine", "+1/+1", 2, 1, 0)]
    [InlineData("P1", "", 1, 1, 3)]
    public void Animation_Module_adds_a_counter_of_a_kind_that_is_there(string target, string kind, int plus, int charge, int poison)
    {
        var game = Start(new Do(target, says: kind == "" ? null : kind, yes: false));
        var it = Put(game, "Animation Module");
        var mine = Mine(game);
        Count(game, mine, "+1/+1", 1);
        Count(game, mine, "charge", 1);
        game.Emit(new PoisonChanged(P1, 2));
        Pay(game, it, "{3}{T}");
        Assert.Equal((plus, charge), (Counters(game, mine), Counters(game, mine, "charge")));
        if (poison > 0) Assert.Equal(poison, game.P1().Poison);
    }

    [Theory]
    [InlineData(1, true, 2)]
    [InlineData(1, false, 0)]
    [InlineData(0, true, 0)]
    public void Boggart_Mischief_blights_for_goblins_that_drain(int creatures, bool yes, int goblins)
    {
        var game = Start(new Do("Mine", yes: yes));
        var mine = creatures == 1 ? Mine(game, 3, 3) : default;
        Foe(game);
        Play(game, "Boggart Mischief", "{2}{B}");
        Assert.Equal(goblins, Tokens(game).Count(x => Looks(game, x.Id) is "1/1 Black Red Creature Goblin" or "1/1 Red Black Creature Goblin"));
        Assert.Equal((goblins, goblins > 0 ? 1 : 0), (Tokens(game).Count, creatures == 1 ? Counters(game, mine, "-1/-1") : 0));
        Dies(game, Foe(game, type: "Goblin"));
        Dies(game, Mine(game, name: "Other"));
        Assert.Equal("20:20", Lives(game));
        Dies(game, goblins > 0 ? Tokens(game)[0].Id : Mine(game, type: "Goblin", name: "Gob"));
        Assert.Equal("21:19", Lives(game));
    }

    [Fact]
    public void Tetravus_sends_out_tetravites_and_calls_them_back()
    {
        var game = Start(new Do(number: 2));
        var it = Play(game, "Tetravus", "{6}");
        Assert.Equal(("4/4 Flying", 3), (Is(game, it), Counters(game, it)));
        Turn(game, P1, Step.Upkeep);
        Assert.Empty(Tokens(game));
        Say(game, "exile", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, "1/1 Colorless Artifact Creature Tetravite, 1/1 Colorless Artifact Creature Tetravite"), (Counters(game, it), Made(game)));
        var token = Tokens(game)[0].Id;
        Assert.Equal("Flying", Kw(game, token));
        var aura = Held(game, "Holy Strength");
        Say(game, "", "Tetravite");
        Assert.False(For(game, aura, "{W}") && Legal(game, aura).Contains(token));
        As(game, "Raise the Alarm", "{1}{W}");
        Of(game).Picks.Clear();
        Say(game, "remove", "no");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2, 0), (Counters(game, it), Tokens(game).Count, On(game, "Tetravite")));
    }

    /// <summary>What the spell may be cast at.</summary>
    static List<ObjectId> Legal(Game game, ObjectId spell)
    {
        As(game, spell, "{W}", settle: false);
        return [.. Of(game).Asked.OfType<ChooseTargets>().Last().Candidates.Where(x => x.IsObject).Select(x => x.Object.Value)];
    }

    [Theory]
    [InlineData(4, 0, 3)]
    [InlineData(4, 12, 3)]
    [InlineData(1, 0, 0)]
    public void Tilonallis_Summoner_calls_attacking_elementals_that_stay_with_the_blessing(int mountains, int more, int made)
    {
        var game = Start();
        var it = Play(game, "Tilonalli's Summoner", "{1}{R}");
        var lands = Lands(game, "Mountain", mountains);
        for (var i = 0; i < more; i++) Stone(game);
        Settle(game);
        Declare(game, it);
        var tokens = Tokens(game);
        Assert.Equal((made, made, made), (tokens.Count, tokens.Count(x => x.Tapped && x.Attacking), tokens.Count(x => Looks(game, x.Id) == "1/1 Red Creature Elemental")));
        Strike(game);
        Assert.Equal(19 - made, Life(game, P1));
        Go(game, Step.End);
        Assert.Equal(more > 0 ? made : 0, Tokens(game).Count);
    }

    [Theory]
    [InlineData(3, true, 3)]
    [InlineData(3, false, 0)]
    [InlineData(0, true, 0)]
    public void Rise_of_the_Hobgoblins_hires_goblins_and_lends_first_strike(int lands, bool yes, int made)
    {
        var game = Start(new Do(number: yes ? null : 0));
        var it = As(game, "Rise of the Hobgoblins", "{R}{W}", settle: false);
        Lands(game, "Forest", lands);
        Settle(game);
        var tokens = Tokens(game);
        Assert.Equal((made, made), (tokens.Count, tokens.Count(x => Looks(game, x.Id) is "1/1 White Red Creature Goblin Soldier" or "1/1 Red White Creature Goblin Soldier")));
        var (green, white, red, foe) = (Mine(game), Mine(game, name: "White", cost: "{W}"), Mine(game, name: "Red", cost: "{R}"), Foe(game, cost: "{R}"));
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) Tire(game, land.Id);
        Assert.False(Offered(game, it, "{G}"));
        Assert.True(Offered(game, it, "{W}"));
        Assert.True(Offered(game, it, "{R}"));
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((false, true, true, false), (Has(game, green, "FirstStrike"), Has(game, white, "FirstStrike"), Has(game, red, "FirstStrike"), Has(game, foe, "FirstStrike")));
        Turn(game, P1);
        Assert.False(Has(game, red, "FirstStrike"));
    }

    [Theory]
    [InlineData(true, true, "20:14", 0)]
    [InlineData(false, true, "20:16", 0)]
    [InlineData(true, false, "20:17", 1)]
    public void Breeches_the_Blastmaker_bets_an_artifact_on_the_second_spell(bool won, bool yes, string lives, int stones)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Breeches, the Blastmaker", "{1}{U}{R}");
        Assert.Equal("3/3 Menace", Is(game, it));
        Stone(game);
        Toss(game, won);
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal((lives, stones), (Lives(game), On(game, "Stone")));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(stones, On(game, "Stone"));
    }

    [Theory]
    [InlineData(2, true, 18, 0)]
    [InlineData(2, false, 20, 2)]
    [InlineData(1, true, 20, 1)]
    public void Knowledge_and_Power_strikes_for_each_scry(int lands, bool yes, int life, int left)
    {
        var game = Start(new Do("P1", yes: yes));
        Play(game, "Knowledge and Power", "{4}{R}");
        var mine = Lands(game, "Forest", lands);
        As(game, "Opt", "{U}");
        Assert.Equal((life, left), (Life(game, P1), mine.Count(x => !Tapped(game, x))));
    }

    [Theory]
    [InlineData(true, 20)]
    [InlineData(false, 13)]
    public void Liege_of_the_Pit_eats_another_creature_or_burns(bool other, int life)
    {
        var game = Start();
        var it = Play(game, "Liege of the Pit", "{5}{B}{B}{B}");
        Assert.Equal("7/7 Flying,Trample", Is(game, it));
        if (other) Mine(game);
        Foe(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((20, other ? 1 : 0), (Life(game), On(game, "Mine")));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((life, 0, Zone.Battlefield), (Life(game), On(game, "Mine"), In(game, it)));
    }

    [Fact]
    public void Liege_of_the_Pit_hides_as_a_morph()
    {
        var game = Start();
        var it = As(game, "Liege of the Pit", "{3}", "face down");
        Assert.Equal("2/2 Colorless Creature", Looks(game, it));
        Pool(game, "{B}{B}{B}{B}");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(), P0);
        Assert.Equal("7/7 Flying,Trample", Is(game, it));
    }

    [Theory]
    [InlineData("Mountain", 5, true, 16)]
    [InlineData("Mountain", 5, false, 20)]
    [InlineData("Forest", 5, true, 20)]
    public void Flameblast_Dragon_breathes_fire_as_it_attacks(string land, int count, bool yes, int life)
    {
        var game = Start(new Do("P1", yes: yes));
        var it = Play(game, "Flameblast Dragon", "{4}{R}{R}");
        Assert.Equal("5/5 Flying", Is(game, it));
        Lands(game, land, count);
        Declare(game, it);
        Assert.Equal(life, Life(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ultra_Magnus_Tactician_brings_an_artifact_creature_and_converts_after_combat(bool yes)
    {
        var game = Start(new Do("Golem", yes: yes));
        var it = Play(game, "Ultra Magnus, Tactician // Ultra Magnus, Armored Carrier", "{4}{R}{G}{W}");
        Assert.Equal("7/7", PT(game, it));
        var golem = Held(game, Golem());
        Held(game, Bear);
        Junk(game);
        Declare(game, it);
        Assert.Equal((yes ? Zone.Battlefield : Zone.Hand, yes, yes), (In(game, golem), Tapped(game, golem), game.State.Object(golem).Attacking));
        Assert.Equal(yes ? "Junk,Test Bear" : "Golem,Junk,Test Bear", HandOf(game));
        Go(game, Step.CombatDamage);
        Assert.Contains("7/7", Looks(game, it));
        Go(game, Step.EndCombat);
        Assert.Equal((yes ? 11 : 13, yes ? "4/7" : "7/7"), (Life(game, P1), PT(game, it)));
        Assert.Equal(yes, Looks(game, it).Contains("Vehicle"));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(3, false)]
    public void Ultra_Magnus_Armored_Carrier_shields_attackers_and_converts_with_formidable_power(int power, bool converts)
    {
        var game = Start();
        var it = Way(game, "Ultra Magnus, Tactician // Ultra Magnus, Armored Carrier", "{2}{R}{G}{W}", "converted");
        Assert.Equal("4/7 Haste", Is(game, it));
        var (mine, home) = (Mine(game, power, 1), Mine(game, 9, 9, "Home"));
        Declare(game, it, mine);
        Assert.Equal((true, true, false, converts ? "7/7" : "4/7"), (Has(game, it, "Indestructible"), Has(game, mine, "Indestructible"), Has(game, home, "Indestructible"), PT(game, it)));
        Turn(game, P1);
        Assert.Equal((false, converts), (Has(game, mine, "Indestructible"), Now(game, it).IsCreature));
    }

    [Fact]
    public void Ultra_Magnus_Tactician_has_ward_two()
    {
        var game = Start();
        var it = Put(game, "Ultra Magnus, Tactician // Ultra Magnus, Armored Carrier");
        Assert.Contains("Ward", string.Join(",", Now(game, it).Keywords));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void The_Celestus_turns_day_and_night_and_loots(bool yes, string flow)
    {
        var game = Start(new Do("Junk", yes: yes));
        var it = Play(game, "The Celestus", "{3}");
        Assert.Equal(("Day", "BGRUW", 20), (game.State.DayNight, TapsFor(game, it), Life(game)));
        Junk(game);
        game.Emit(new Untapped(it));
        OnlyAsASorcery(game, it, "{3}{T}");
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Night", 21, flow), (game.State.DayNight, Life(game), Flow(game)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}");
        Assert.Equal(("Day", 22), (game.State.DayNight, Life(game)));
    }

    [Theory]
    [InlineData(0, true, "1-1")]
    [InlineData(2, true, "3-1")]
    [InlineData(2, false, "0-0")]
    public void Sanctum_of_Calm_Waters_draws_for_each_Shrine(int more, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Sanctum of Calm Waters", "{3}{U}");
        for (var i = 0; i < more; i++) Put(game, Shrine(), P0);
        Put(game, Shrine(), P1);
        Turn(game, P1);
        Settle(game);
        Assert.Equal("0-0", Flow(game));
        Turn(game, P0);
        Settle(game);
        Assert.Equal(flow, Flow(game));
        Go(game, Step.Main2);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Baral_loots_when_your_spell_counters_a_spell(bool yes, string flow)
    {
        var game = Start(new Do("Trick", yes: yes));
        Play(game, "Baral, Chief of Compliance", "{1}{U}");
        var spell = Spell(game, "{5}", by: P1, settle: false);
        As(game, "Cancel", "{U}{U}");
        Assert.Equal((Zone.Graveyard, flow), (In(game, spell), Flow(game)));
        Spell(game, "{5}", by: P1, settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Smugglers_Copter_loots_as_it_attacks_or_blocks(bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Smuggler's Copter", "{2}");
        Mine(game, 1, 1);
        Pay(game, it);
        Assert.Equal("3/3 Flying", Is(game, it));
        Declare(game, it);
        Assert.Equal(flow, Flow(game));
        Turn(game, P1);
        foreach (var x in game.State.Battlefield.ToList()) game.Emit(new Untapped(x.Id));
        var foe = Foe(game);
        Pay(game, it);
        Declare(game, foe);
        Blocks(game, (it, foe));
        Assert.Equal(yes ? "2-2" : "0-0", Flow(game));
    }

    [Theory]
    [InlineData("{2}{R}", true, "6/3", "Foe")]
    [InlineData("{2}{G}", true, "6/3", "Foe")]
    [InlineData("{2}{W}", true, "3/3", "")]
    [InlineData("{2}{R}", false, "3/3", "")]
    public void Neyith_pays_to_double_a_creature_that_must_be_blocked(string mana, bool yes, string size, string blocks)
    {
        var game = Start(new Do("Mine", yes: yes));
        Play(game, "Neyith of the Dire Hunt", "{2}{G}{G}");
        var mine = Mine(game, 2, 3);

        game.Emit(new TemporaryEffectAdded(new TemporaryEffect(mine, 1, 0, [], game.State.Turn)));
        Foe(game);
        Lands(game, "Wastes", 2);
        Put(game, mana.Contains('R') ? "Mountain" : mana.Contains('G') ? "Forest" : "Plains");
        Declare(game, mine);
        Assert.Equal((size, blocks), (PT(game, mine), Blocks(game)));
        Assert.Equal(blocks == "" ? 0 : 1, Hand(game));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, mine));
    }

    [Theory]
    [InlineData(1, true, "1-1")]
    [InlineData(1, false, "0-0")]
    [InlineData(0, true, "0-0")]
    public void Burning_Tree_Vandal_rummages_as_it_attacks(int held, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Burning-Tree Vandal", "{2}{R}");
        Assert.True(PT(game, it) == "3/2" || Is(game, it) == "2/1 Haste", Is(game, it));
        for (var i = 0; i < held; i++) Junk(game);
        Declare(game, it);
        Assert.Equal(flow, Flow(game));
    }

    [Theory]
    [InlineData(1, true, "1-1")]
    [InlineData(1, false, "0-0")]
    [InlineData(0, true, "0-0")]
    public void Artists_Talent_rummages_for_noncreature_spells(int held, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Play(game, "Artist's Talent", "{1}{R}");
        for (var i = 0; i < held; i++) Junk(game);
        As(game, Creature("Ox"), "{1}{G}");
        Assert.Equal("0-0", Flow(game));
        Spell(game, "{1}");
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Artists_Talent_makes_spells_cheaper_and_burn_worse()
    {
        var game = Start(new Do("P1", yes: false));
        var it = Put(game, "Artist's Talent");
        Assert.False(For(game, Junk(game), ""));
        Pay(game, it, "{2}{R}");
        Assert.True(For(game, Junk(game), ""));
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(17, Life(game, P1));
        Pay(game, it, "{2}{R}");
        As(game, "Lightning Bolt", "{R}");
        Assert.Equal(12, Life(game, P1));
        var (mine, foe) = (Mine(game), Foe(game, 1, 9));
        Hit(game, mine, P1, 2);
        Hit(game, mine, foe, 1);
        Assert.Equal((10, 3), (Life(game, P1), Damage(game, foe)));
    }

    [Theory]
    [InlineData(2, true, "3-2")]
    [InlineData(0, true, "3-0")]
    [InlineData(2, false, "0-0")]
    public void Phyrexian_Dragon_Engine_trades_the_hand_when_unearthed(int held, bool yes, string flow)
    {
        var game = Start(new Do(yes: yes));
        Say(game, "first", "yes");
        var it = Play(game, "Phyrexian Dragon Engine // Mishra, Lost to Phyrexia", "{3}");
        for (var i = 0; i < held; i++) Junk(game);
        Assert.Equal(("2/2 DoubleStrike", "0-0"), (Is(game, it), Flow(game)));
        Dies(game, it);
        Pay(game, it, "{3}{R}{R}");
        Assert.Equal((Zone.Battlefield, flow, true), (In(game, it), Flow(game), Has(game, it, "Haste")));
        Begin(game, Step.End);
        Assert.Equal(Zone.Exile, In(game, it));
    }

    static ObjectId Mishra(Game game, params string[] modes)
    {
        foreach (var mode in modes) Of(game).Options.Enqueue(mode);
        ObjectId one = Put(game, "Phyrexian Dragon Engine // Mishra, Lost to Phyrexia"), two = Put(game, "Mishra, Claimed by Gix // Mishra, Lost to Phyrexia");
        Assert.True(game.MeldPair(one, two, "Mishra, Lost to Phyrexia"));
        Settle(game);
        return game.State.Battlefield.Single(x => x.Card.Name == "Mishra, Lost to Phyrexia").Id;
    }

    [Fact]
    public void Mishra_Lost_to_Phyrexia_chooses_three_of_six_as_it_enters_and_attacks()
    {
        var game = Start(new Do("P1|Stone"));
        var (foe, stone) = (Foe(game, 2, 1), Stone(game, P1));
        for (var i = 0; i < 3; i++) Junk(game, P1);
        var it = Mishra(game, "discards two", "3 damage", "destroy target artifact");
        Assert.Equal((1, 17, Zone.Graveyard, Zone.Battlefield, 0), (Hand(game, P1), Life(game, P1), In(game, stone), In(game, foe), Tokens(game).Count));
        Assert.Equal("9/9", PT(game, it));
        foreach (var mode in new[] { "menace and trample", "-1/-1", "powerstone" }) Of(game).Options.Enqueue(mode);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, 2, true, "9/9 Menace,Trample"), (In(game, foe), On(game, "Powerstone"), Tokens(game).All(x => x.Tapped), Is(game, it)));
        Assert.Equal((1, 17), (Hand(game, P1), Life(game, P1)));
    }

    [Theory]
    [InlineData(2, true, "3-0", 2)]
    [InlineData(0, true, "3-0", 0)]
    [InlineData(2, false, "0-0", 0)]
    public void Herigast_exiles_the_hand_for_three_cards_as_it_is_cast(int held, bool yes, string flow, int exiled)
    {
        var game = Start(new Do(yes: yes));
        for (var i = 0; i < held; i++) Junk(game);
        var it = As(game, "Herigast, Erupting Nullkite", "{9}");
        Assert.Equal(("6/6 Flying", flow, exiled), (Is(game, it), Flow(game), game.P0().ZoneList(Zone.Exile).Count));
    }

    [Fact]
    public void Herigast_emerges_and_lets_other_creatures_emerge()
    {
        var game = Start(new Do("Four", no: "exile your hand"));
        Mine(game, name: "Four", cost: "{4}");
        var it = Held(game, "Herigast, Erupting Nullkite");
        Assert.False(For(game, it, "{1}{R}{R}", "with emerge"));
        As(game, it, "{2}{R}{R}", "with emerge");
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), On(game, "Four")));
        Mine(game, name: "Four", cost: "{4}");
        var ox = Held(game, Creature("Ox", cost: "{5}{G}"));
        Assert.Equal((false, false), (For(game, ox, "{1}"), For(game, Junk(game), "", "with emerge")));
        As(game, ox, "{1}{G}", "with emerge");
        Assert.Equal((Zone.Battlefield, 0), (In(game, ox), On(game, "Four")));
    }

    [Theory]
    [InlineData(3, true, 1, "1-0")]
    [InlineData(4, true, 1, "1-0")]
    [InlineData(3, false, 2, "0-0")]
    public void The_Goose_Mother_lays_food_and_trades_it_for_cards(int x, bool yes, int left, string flow)
    {
        var game = Start(new Do(yes: yes));
        var it = As(game, "The Goose Mother", $"{{{x}}}{{G}}{{U}}");
        Assert.Equal(($"{2 + x}/{2 + x} Flying", 2), (Is(game, it), On(game, "Food")));
        game.Emit(new SummoningSicknessCleared(P0));
        Declare(game, it);
        Assert.Equal((left, flow), (On(game, "Food"), Flow(game)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Wilhelt_raises_decayed_zombies_and_trades_them_for_cards(bool yes)
    {
        var game = Start(new Do("Zombie", yes: yes));
        var it = Play(game, "Wilhelt, the Rotcleaver", "{2}{U}{B}");
        Dies(game, Mine(game));
        Dies(game, Foe(game, type: "Zombie"));
        Assert.Empty(Tokens(game));
        Dies(game, Mine(game, type: "Zombie"));
        var token = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Black Creature Zombie", true), (Looks(game, token), Has(game, token, "Decayed")));
        Turn(game, P1, Step.End);
        Assert.Single(Tokens(game));
        Turn(game, P0, Step.End);
        Assert.Equal((yes ? 0 : 1, yes ? 1 : 0, Zone.Battlefield), (Tokens(game).Count, Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sephiroth_Fabled_SOLDIER_sacrifices_for_a_card_and_drains_for_each_death(bool yes)
    {
        var game = Start(new Do("Mine", yes: yes));
        Mine(game);
        var it = Play(game, "Sephiroth, Fabled SOLDIER // Sephiroth, One-Winged Angel", "{2}{B}");
        Assert.Equal(("3/3", yes ? 1 : 0, yes ? "21:19" : "20:20"), (PT(game, it), Hand(game), Lives(game)));
        if (!yes) return;
        Mine(game);
        Turn(game, P0);
        Declare(game, it);
        Assert.Equal((2, "22:18", "3/3"), (Hand(game), Lives(game), PT(game, it)));
        Declare(game, it);
        Assert.Equal(2, Hand(game));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Sephiroth_becomes_the_One_Winged_Angel_with_the_fourth_death(int sacrificed)
    {
        var game = Start();
        var it = Put(game, "Sephiroth, Fabled SOLDIER // Sephiroth, One-Winged Angel");
        Settle(game);
        for (var i = 0; i < 3; i++) Dies(game, Foe(game));
        Assert.Equal(("23:17", "3/3", 0), (Lives(game), Is(game, it), game.State.Emblems.Count()));
        Dies(game, Foe(game));
        Assert.Equal(("24:16", "5/5 Flying", 1), (Lives(game), Is(game, it), game.State.Emblems.Count()));
        ObjectId[] mine = [Mine(game, name: "A"), Mine(game, name: "B"), Mine(game, name: "C")];
        Say(game, "sacrifice", sacrificed == 0 ? "none" : "A|B");
        Say(game, "target", "P1");
        Declare(game, it);
        Assert.Equal((sacrificed, mine.Length - sacrificed, $"{24 + sacrificed}:{16 - sacrificed}"), (Hand(game), mine.Count(x => In(game, x) == Zone.Battlefield), Lives(game)));
    }

    [Theory]
    [InlineData("Ox:7", true)]
    [InlineData("Forest", true)]
    [InlineData("Ox:7", false)]
    public void Intet_hides_a_card_to_play_for_free_while_it_stays(string card, bool pays)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Intet, the Dreamer", "{3}{G}{U}{R}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var id = Deck(game, card)[0];
        Declare(game, it);
        Lands(game, "Island", 3);
        Strike(game);
        Assert.Equal(pays ? Zone.Exile : Zone.Library, In(game, id));
        if (!pays) return;
        Assert.True(game.State.Object(id).FaceDown);
        foreach (var land in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) Tire(game, land.Id);
        Turn(game, P1);
        Turn(game, P0);
        bool Free()
        {
            Pool(game, "");
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).Any(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id);
        }
        Assert.True(Free());
        var copy = game.LegalActions(P0).First(x => x is CastSpell cast && cast.Card == id || x is PlayLand land && land.Card == id);
        Dies(game, it);
        Assert.False(Free());
        Assert.NotNull(copy);
    }

    [Theory]
    [InlineData(1, 1, true, 2)]
    [InlineData(0, 3, true, 1)]
    [InlineData(1, 3, false, 0)]
    public void Whispering_Specter_is_sacrificed_for_a_discard_per_poison_counter(int poison, int held, bool yes, int gone)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Whispering Specter", "{1}{B}{B}");
        Assert.Equal("1/1 Flying,Infect", Is(game, it));
        if (poison > 0) game.Emit(new PoisonChanged(P1, poison));
        for (var i = 0; i < held; i++) Junk(game, P1);
        Declare(game, it);
        Strike(game);
        Assert.Equal((20, poison + 1, Math.Max(0, held - gone), yes ? Zone.Graveyard : Zone.Battlefield), (Life(game, P1), game.P1().Poison, Hand(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(2, true, 3)]
    [InlineData(2, false, 0)]
    [InlineData(1, true, 0)]
    public void Cradle_of_Vitality_turns_life_into_counters(int lands, bool yes, int counters)
    {
        var game = Start(new Do("Mine", yes: yes));
        Play(game, "Cradle of Vitality", "{3}{W}");
        var mine = Mine(game);
        Lands(game, "Plains", lands);
        Gain(game, 2, P1);
        Assert.Equal(0, Counters(game, mine));
        Gain(game, 3);
        Assert.Equal(counters, Counters(game, mine));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Megatron_Tyrant_converts_for_the_life_opponents_lost(bool yes)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Megatron, Tyrant // Megatron, Destructive Force", "{3}{R}{W}{B}");
        Assert.Equal("7/5", PT(game, it));
        game.ChangeLife(P1, -2, "test");
        game.ChangeLife(P1, 5, "test");
        game.ChangeLife(P0, -4, "test");
        game.Emit(new StepBegan(Step.Main1, P0));
        Settle(game);
        Assert.Equal("7/5", PT(game, it));
        Pool(game, "");
        game.Emit(new StepBegan(Step.Main2, P0));
        Settle(game);
        Assert.Equal((yes ? "4/5" : "7/5", yes ? "CC" : ""), (PT(game, it), Pooled(game)));
    }

    [Fact]
    public void Megatron_Tyrant_silences_opponents_in_combat()
    {
        var game = Start();
        Put(game, "Megatron, Tyrant // Megatron, Destructive Force");
        var (theirs, mine) = (Held(game, "Shock", P1), Held(game, "Shock"));
        Assert.True(For(game, theirs, "{R}", by: P1));
        Go(game, Step.BeginCombat);
        Assert.Equal((false, true), (For(game, theirs, "{R}", by: P1), For(game, mine, "{R}")));
    }

    [Theory]
    [InlineData(5, 3, 17, "7/5")]
    [InlineData(3, 3, 20, "4/5")]
    public void Megatron_Destructive_Force_shoots_an_artifact_and_converts_for_the_excess(int value, int toughness, int life, string size)
    {
        var game = Start(new Do("Stone|Foe"));
        var it = Way(game, "Megatron, Tyrant // Megatron, Destructive Force", "{1}{R}{W}{B}", "converted");
        Assert.Equal("4/5", PT(game, it));
        Put(game, Thing("Stone", $"{{{value}}}", "Artifact"), P0);
        var foe = Foe(game, 2, toughness);
        Declare(game, it);
        Assert.Equal((Zone.Graveyard, 0, value > toughness ? 20 - value + toughness : life, size), (In(game, foe), On(game, "Stone"), Life(game, P1), PT(game, it)));
    }

    [Theory]
    [InlineData(3, false)]
    [InlineData(2, true)]
    public void Intervention_Pact_prevents_once_and_must_be_paid_for(int plains, bool loses)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 4, 4);
        As(game, "Intervention Pact", "");
        Hit(game, foe, P0, 4);
        Assert.Equal(24, Life(game));
        Hit(game, foe, P0, 4);
        Assert.Equal(20, Life(game));
        var lands = Lands(game, "Plains", plains);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((false, 0), (game.State.Over, lands.Count(x => Tapped(game, x))));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((loses, loses ? P1 : null), (game.State.Over, game.State.Winner));
        if (loses) return;
        Assert.Equal(3, lands.Count(x => Tapped(game, x)));
        Turn(game, P0, Step.Upkeep);
        Assert.False(game.State.Over);
    }

    [Fact]
    public void Lich_trades_life_for_cards_and_damage_for_permanents()
    {
        var game = Start(new Do("Stone|Ring"));
        Gain(game, 3);
        var it = Play(game, "Lich", "{B}{B}{B}{B}");
        Assert.Equal((0, false), (Life(game), game.State.Over));
        Gain(game, 2);
        Assert.Equal((0, 2), (Life(game), Hand(game)));
        for (var i = 0; i < 3; i++) Stone(game);
        As(game, "Raise the Alarm", "{1}{W}");
        var foe = Foe(game);
        Hit(game, foe, P0, 2);
        Assert.Equal((-2, 1, 2, false), (Life(game), On(game, "Stone"), Tokens(game).Count, game.State.Over));
        Hit(game, foe, P0, 3);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
        Assert.Equal(-5, Life(game));
    }

    [Fact]
    public void Lich_put_into_the_graveyard_loses_the_game_even_with_life()
    {
        var game = Start();
        var it = Play(game, "Lich", "{B}{B}{B}{B}");
        game.Emit(new LifeChanged(P0, 5, "test"));
        Assert.Equal(5, Life(game));
        Dies(game, it);
        Assert.Equal((true, P1), (game.State.Over, game.State.Winner));
    }

    [Theory]
    [InlineData(2, true, true)]
    [InlineData(1, true, false)]
    [InlineData(2, false, false)]
    public void Caparocti_taps_two_to_discover_three(int others, bool yes, bool discovers)
    {
        var game = Start(new Do("Stone|Mine", yes: yes));
        var it = Play(game, "Caparocti Sunborn", "{2}{R}{W}");
        var stone = Stone(game);
        if (others == 2) Mine(game);
        Foe(game);
        var cards = Deck(game, "Forest Elk:4 Ox:3 Cat:1");
        Declare(game, it);
        Assert.Equal(("4/4", discovers, discovers ? "Library,Library,Battlefield,Library" : "Library,Library,Library,Library"), (PT(game, it), Tapped(game, stone), Zones(game, cards)));
        Assert.Equal(discovers ? "Cat" : "Forest", TopOf(game, 1));
    }

    [Theory]
    [InlineData("Ox", 16, 4)]
    [InlineData("none", 20, 0)]
    public void Nyla_exiles_a_creature_card_for_clues_and_returns_it_when_they_are_gone(string wants, int life, int clues)
    {
        var game = Start(new Do(wants, few: true));
        var ox = Grave(game, Creature("Ox", cost: "{3}{G}"));
        Grave(game, Creature("Theirs"), P1);
        Say(game, "", wants);
        var it = Play(game, "Nyla, Shirshu Sleuth", "{4}{B}");
        Assert.Equal(("4/5", life, clues, clues > 0 ? Zone.Exile : Zone.Graveyard), (PT(game, it), Life(game), On(game, "Clue"), In(game, ox)));
        Begin(game, Step.End);
        if (clues == 0) return;
        Assert.Equal(Zone.Exile, In(game, ox));
        foreach (var token in Tokens(game)) game.Sacrifice(P0, token.Id);
        Turn(game, P0, Step.End);
        Assert.Equal(Zone.Hand, In(game, ox));
    }

    [Theory]
    [InlineData(3, true, "10/10 Trample")]
    [InlineData(3, false, "5/5")]
    [InlineData(2, true, "5/5")]
    public void Arahbo_strengthens_cats_and_pays_to_double_an_attacker(int lands, bool yes, string size)
    {
        var game = Start(new Do("Cat", yes: yes));
        var it = Play(game, "Arahbo, Roar of the World", "{3}{G}{W}");
        var (cat, bear) = (Mine(game, name: "Cat", type: "Cat"), Mine(game));
        foreach (var land in new[] { "Forest", "Plains", "Wastes" }.Take(lands)) Put(game, land);
        Declare(game, cat, bear, it);
        Assert.Equal(("5/5", size, "2/2"), (PT(game, it), Is(game, cat), PT(game, bear)));
        Turn(game, P1);
        Assert.Equal("2/2", Is(game, cat));
        Go(game, Step.BeginCombat);
        Assert.Equal("2/2", Is(game, cat));
    }

    [Theory]
    [InlineData(3, 2, true)]
    [InlineData(3, 3, true)]
    [InlineData(3, 0, false)]
    [InlineData(0, 2, false)]
    public void Pia_Nalaar_Chief_Mechanic_builds_a_jet_for_energy(int energy, int paid, bool made)
    {
        var game = Start(new Do(number: paid, yes: paid > 0));
        Play(game, "Pia Nalaar, Chief Mechanic", "{G}{U}{R}");
        if (energy > 0) game.Emit(new EnergyChanged(P0, energy));
        Begin(game, Step.End);
        Assert.Equal((made ? energy - paid : energy, made ? 1 : 0), (game.P0().Energy, Tokens(game).Count));
        if (!made) return;
        var jet = Tokens(game).Single();
        Assert.Equal(("Nalaar Aetherjet", "Colorless Artifact Vehicle", "Flying"), (jet.Card.Name, Looks(game, jet.Id), Kw(game, jet.Id)));
        Mine(game);
        Pay(game, jet.Id);
        Assert.Equal($"{paid}/{paid}", PT(game, jet.Id));
    }

    [Fact]
    public void Pia_Nalaar_Chief_Mechanic_gets_energy_for_hits_of_artifact_creatures()
    {
        var game = Start();
        var it = Put(game, "Pia Nalaar, Chief Mechanic");
        var (one, two) = (Put(game, Golem("One"), P0), Put(game, Golem("Two"), P0));
        Declare(game, it, one, two);
        Strike(game);
        Assert.Equal(2, game.P0().Energy);
        Turn(game, P0);
        game.Emit(new Untapped(it));
        Declare(game, it);
        Strike(game);
        Assert.Equal(2, game.P0().Energy);
    }

    // ---- siblings of what was mended ----

    [Theory]
    [InlineData("P1", 19, 3)]
    [InlineData("Jace Beleren", 20, 2)]
    public void Curse_of_the_Pierced_Heart_burns_a_player_or_one_of_their_planeswalkers(string wants, int life, int loyalty)
    {
        var game = Start(new Do("P1"));
        var (jace, mine) = (Put(game, "Jace Beleren", P1), Put(game, "Liliana of the Veil"));
        As(game, "Curse of the Pierced Heart", "{1}{R}");
        Say(game, "deal the damage", wants);
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((20, 3), (Life(game, P1), Counters(game, jace, "loyalty")));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Jace Beleren,P1", life, loyalty), (Offer(game), Life(game, P1), Counters(game, jace, "loyalty")));
        Assert.Equal(20, Life(game));
    }

    [Theory]
    [InlineData("Knight of Grace", "HexproofFromBlack")]
    [InlineData("White Knight", "Protection,ProtectionFromBlack")]
    [InlineData("Slippery Bogle", "Hexproof")]
    public void Eater_of_Virtue_hands_on_hexproof_and_protection_from_what_the_dead_had_them(string dead, string keywords)
    {
        var game = Start(new Do(dead));
        var (it, knight) = (Put(game, "Eater of Virtue"), Put(game, dead));
        Pay(game, it, "{1}");
        Dies(game, knight);
        Assert.Equal(Zone.Exile, In(game, knight));
        var mine = Mine(game);
        Then(game, "Mine");
        Pay(game, it, "{1}");
        Assert.Equal(keywords, string.Join(",", Kw(game, mine).Split(',').Where(x => x != "FirstStrike")));
    }

    [Theory]
    [InlineData(true, "Forest,Forest", 1)]
    [InlineData(false, "", 0)]
    public void Canoptek_Wraith_finds_lands_only_for_what_it_asks(bool pays, string found, int shuffled)
    {
        var game = Start();
        var it = Play(game, "Canoptek Wraith", "{3}");
        var forest = Put(game, "Forest");
        Tire(game, forest);
        var cards = Deck(game, "Island Forest Plains Forest Forest");
        var before = Shuffles(game);
        for (var i = 0; i < 3; i++) Put(game, "Wastes");
        Then(game, "Forest");
        Say(game, "You may", pays ? "yes" : "no");
        Declare(game, it);
        Blocks(game);
        Strike(game);
        Assert.Equal((found, shuffled, pays ? Zone.Graveyard : Zone.Battlefield), (string.Join(",", cards.Where(x => In(game, x) == Zone.Battlefield && Tapped(game, x)).Select(x => game.State.Object(x).Card.Name)), Shuffles(game) - before, In(game, it)));
    }

    [Theory]
    [InlineData(true, 15)]
    [InlineData(false, 20)]
    public void Indoraptor_hurts_an_opponent_who_sacrifices_nothing(bool refuses, int life)
    {
        var game = Start(null, new Do(yes: !refuses));
        var it = Put(game, "Indoraptor, the Perfect Hybrid");
        Count(game, it, "+1/+1", 2);
        var foe = Foe(game);
        game.DealDamage(foe, TargetRef.Of(it), 1, combat: false);
        Settle(game);
        Assert.Equal((20, life, refuses ? Zone.Battlefield : Zone.Graveyard), (Life(game), Life(game, P1), In(game, foe)));
    }

    [Fact]
    public void Bleeding_Effect_lends_hexproof_from_a_color_as_what_it_is()
    {
        var game = Start();
        Put(game, "Bleeding Effect");
        var mine = Mine(game);
        Grave(game, "Knight of Grace");
        Go(game, Step.BeginCombat);
        Assert.Equal("FirstStrike,HexproofFromBlack", Kw(game, mine));
        Grave(game, Body("Dead", keywords: "Hexproof"));
        Turn(game, P0);
        Go(game, Step.BeginCombat);
        Assert.Equal("FirstStrike,Hexproof,HexproofFromBlack", Kw(game, mine));
    }

    [Fact]
    public void Kathril_puts_a_counter_of_hexproof_from_a_color()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Grave(game, "Knight of Grace");
        var it = Play(game, "Kathril, Aspect Warper", "{2}{W}{B}{G}");
        Assert.Equal(("FirstStrike,HexproofFromBlack", "5/5"), (Kw(game, mine), Is(game, it)));
        var (doom, bolt) = (Held(game, "Doom Blade", P1), Held(game, "Lightning Bolt", P1));
        As(game, bolt, "{R}", by: P1, settle: false);
        Assert.Contains("Mine", Offer(game, "", P1));
        Settle(game);
        Assert.False(For(game, doom, "{1}{B}", by: P1));
        Mine(game, name: "Other");
        As(game, doom, "{1}{B}", by: P1, settle: false);
        Assert.Equal("Other", Offer(game, "", P1));
    }

    [Fact]
    public void Claim_Jumper_shuffles_after_a_second_search_is_refused()
    {
        var game = Start();
        for (var i = 0; i < 4; i++) Put(game, "Island", P1);
        var cards = Deck(game, "Plains Plains Island");
        var before = Shuffles(game);
        Of(game).Yeses.Enqueue(true);
        Of(game).Yeses.Enqueue(false);
        Play(game, "Claim Jumper", "{2}{W}");
        Assert.Equal((1, 1), (cards.Count(x => In(game, x) == Zone.Battlefield), Shuffles(game) - before));
    }

    [Fact]
    public void Idol_of_Endurance_used_twice_lets_two_be_cast()
    {
        var game = Start();
        Grave(game, Body("One", cost: "{W}"));
        Grave(game, Body("Two", cost: "{1}{W}"));
        Grave(game, Body("Three", cost: "{2}{W}"));
        var it = Play(game, "Idol of Endurance", "{2}{W}");
        Turn(game, P0);
        var cards = ExileOf(game).Split(',').ToList();
        Assert.Equal(3, cards.Count);
        int Free()
        {
            Pool(game, "", P0);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<CastSpell>().Where(x => x.Free).Select(x => x.Card).Distinct().Count();
        }
        Pay(game, it, "{1}{W}");
        game.Emit(new Untapped(it));
        Pay(game, it, "{1}{W}");
        Assert.Equal(3, Free());
        void One()
        {
            game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Free), P0);
            Settle(game);
        }
        One();
        Assert.Equal(2, Free());
        One();
        Assert.Equal(0, Free());
    }

}
