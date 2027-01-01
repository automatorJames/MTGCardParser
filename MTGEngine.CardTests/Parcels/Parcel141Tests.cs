using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 141: cards each with an ability that no other card has.</summary>
public sealed class Parcel141Tests : CardPlay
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

        /// <summary>Whom an attacker attacks, if not the player.</summary>
        public readonly Dictionary<ObjectId, TargetRef> Aims = [];

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (decision is ChooseAttackers && rest.Attacking is { } going && Aims.Count > 0)
                return new DecisionResponse(Objects: [.. going.Where(x => !Aims.ContainsKey(x))], Attacks: [.. going.Where(Aims.ContainsKey).Select(x => (x, Aims[x]))]);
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

    /// <summary>Whether a choice among just these was ever asked for.</summary>
    static bool Offers(Game game, string names) => Of(game).Asked.OfType<ChooseTargets>().Any(x => string.Join(",", x.Candidates.Select(c => Name(game.State, c)).Order()) == names);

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

    static int Damage(Game game, ObjectId id) => game.State.Object(id).Damage;

    static string Made(Game game, PlayerId? of = null) => string.Join(", ", Tokens(game, of).Select(x => Looks(game, x.Id)).Order());

    static string All(Game game, ObjectId id, params string[] keywords) => string.Join(",", keywords.Where(x => Has(game, id, x)));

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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Megamorph" or "PartnerWith" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "CumulativeUpkeep" or "Vanishing" or "Foretell" or "Firebending" or "LivingMetal" or "Crew" or "Hideaway" or "Unearth" or "Typecycling")).Order());

    /// <summary>"4/4 Flying,Trample": size and every keyword but those that say how it is cast or cycled.</summary>
    static string Is(Game game, params ObjectId[] ids) => string.Join("; ", ids.Select(x => $"{PT(game, x)} {Kw(game, x)}".Trim()));

    static string Turned(Game game, params ObjectId[] ids) => string.Concat(ids.Select(x => Tapped(game, x) ? "T" : "U"));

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

    /// <summary>Takes all but this many cards from a library.</summary>
    static void Thin(Game game, int left, PlayerId? of = null)
    {
        foreach (var id in game.State.Player(of ?? P0).Library.Skip(left).ToList()) game.MoveToZone(id, Zone.Exile);
    }

    /// <summary>Has the next coins come up as said ("WWL").</summary>
    static void Toss(Game game, string coins)
    {
        bool Right()
        {
            var ahead = game.Rng.Copy();
            return coins.All(x => ahead.Next(2) == 0 == (x == 'W'));
        }
        while (!Right()) game.Rng.Next();
    }

    static bool CanTurnUp(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().Any(x => x.Permanent == card);
    }

    static void TurnUp(Game game, ObjectId card, string mana)
    {
        foreach (var less in TooLittle(mana)) Assert.False(CanTurnUp(game, card, less), $"turned up for {less}");
        Assert.True(CanTurnUp(game, card, mana), "can't be turned up");
        game.Take(game.LegalActions(P0).OfType<TurnFaceUp>().Single(x => x.Permanent == card), P0);
        Settle(game);
    }

    static PlayerId Whose(Game game, ObjectId id) => game.State.Object(id).Controller;

    /// <summary>What attacks though its player wants nothing to.</summary>
    static string AttacksUnbidden(Game game) => Declare(game);

    static bool FaceDown(Game game, ObjectId id) => game.State.Object(id).FaceDown;

    /// <summary>Uses an ability that wants an {X}, for exactly this mana.</summary>
    static void UseX(Game game, ObjectId source, string mana, int x, string text = "", bool settle = true, int left = 0, PlayerId? by = null)
    {
        Say(game, "Choose X", x.ToString(), by);
        Pay(game, source, mana, text, by, settle, x: true, left: left);
    }

    static ObjectId Token(Game game, CardDefinition card, PlayerId? of = null)
    {
        var id = new ObjectId(game.State.NextObjectId);
        game.Emit(new ObjectCreated(new GameObject(id, card with { IsToken = true }, of ?? P0, of ?? P0, Zone.Battlefield)));
        game.Emit(new SummoningSicknessCleared(of ?? P0));
        return id;
    }

    [Theory]
    [InlineData(false, 19, 16)]
    [InlineData(true, 13, 10)]
    public void Cho_Arrim_Alchemist_turns_the_next_damage_of_the_chosen_source_into_life(bool nextTurn, int first, int second)
    {
        var game = Start(new Do("Junk|Foe"));
        var (foe, other) = (Foe(game, 3, 3), Foe(game, 4, 4, "Other"));
        var it = Play(game, "Cho-Arrim Alchemist", "{W}");
        Assert.False(Offered(game, it, "{1}{W}{W}"));
        Junk(game);
        Pay(game, it, "{1}{W}{W}{T}");
        Assert.Equal("Junk", GraveOf(game));
        Hit(game, foe, it, 0);
        Hit(game, other, P0, 4);
        if (nextTurn) Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(first, Life(game));
        Hit(game, foe, P0, 3);
        Assert.Equal(second, Life(game));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Soul_Ransom_is_bought_back_by_an_opponent_who_discards_two(bool gone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Soul Ransom", "{2}{U}{B}");
        Assert.Equal(P0, Whose(game, foe));
        Junk(game); Junk(game); Junk(game, P1);
        Assert.False(Offered(game, it));
        Assert.False(Offered(game, it, by: P1));
        Junk(game, P1);
        Pay(game, it, by: P1, settle: false);
        Assert.Equal(("Junk,Junk", 0), (GraveOf(game, P1), Hand(game, P1)));
        if (gone) game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Graveyard, P1, 4, 0), (In(game, it), Whose(game, foe), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Necropolis_grows_by_the_mana_value_of_the_creature_card_exiled()
    {
        var game = Start(new Do("Ogre"));
        var it = Play(game, "Necropolis", "{5}");
        Assert.Equal("0/1 Defender", Is(game, it));
        Grave(game, Trick("{7}"));
        Grave(game, Bear, P1);
        Assert.False(Offered(game, it));
        Grave(game, Bear);
        var ogre = Grave(game, Creature("Ogre", cost: "{2}{R}{R}"));
        Pay(game, it);
        Assert.Equal((Zone.Exile, 4, "0/5", "Test Bear,Trick"), (In(game, ogre), Counters(game, it, "+0/+1"), PT(game, it), GraveOf(game)));
    }

    [Fact]
    public void Campfire_gives_life_and_at_last_shuffles_your_graveyard_away()
    {
        var game = Start();
        var it = Play(game, "Campfire", "{1}");
        Pay(game, it, "{1}{T}", "gain 2 life");
        Assert.Equal(22, Life(game));
        game.Emit(new Untapped(it));
        Grave(game, Bear); Grave(game, Trick()); Grave(game, Bear, P1); Junk(game);
        var (library, shuffles) = (Library(game), Shuffles(game));
        Pay(game, it, "{2}{T}", "commanders");
        Assert.Equal((Zone.Exile, library + 2, shuffles + 1, "", "Test Bear", "Junk"), (In(game, it), Library(game), Shuffles(game), GraveOf(game), GraveOf(game, P1), HandOf(game)));
    }

    [Theory]
    [InlineData(2, "Foe", "Dear")]
    [InlineData(0, "Chip", "Dear,Foe")]
    public void HELIOS_One_destroys_a_nonland_permanent_of_the_mana_value_paid_in_energy(int x, string offered, string left)
    {
        var game = Start(new Do("Foe|Chip"));
        var it = PlayLand(game, "HELIOS One");
        Assert.Equal("C", TapsFor(game, it));
        for (var i = 0; i < 3; i++) { game.Emit(new Untapped(it)); Pay(game, it, "{1}{T}", "energy"); }
        game.Emit(new Untapped(it));
        Assert.Equal(3, game.P0().Energy);
        Foe(game); Foe(game, name: "Dear", cost: "{4}"); Put(game, "Plains", P1);
        if (x == 0) Token(game, Thing("Chip", "", "Artifact"), P1);
        OnlyAsASorcery(game, it, "{3}{T}", "destroy");
        UseX(game, it, "{3}{T}", x, "destroy");
        Assert.Equal((3 - x, Zone.Graveyard), (game.P0().Energy, In(game, it)));
        Assert.Equal(offered == "Foe" ? "Foe" : "", GraveOf(game, P1));
        Assert.Equal(left, string.Join(",", game.State.Battlefield.Where(c => c.Controller == P1 && c.Card.Name != "Plains").Select(c => c.Card.Name).Order()));
    }

    [Fact]
    public void Skeleton_Scavengers_pays_for_each_counter_and_grows_as_it_regenerates()
    {
        var game = Start();
        var it = Play(game, "Skeleton Scavengers", "{2}{B}");
        Assert.Equal("1/1", PT(game, it));
        Pay(game, it, "{1}");
        Assert.Equal(1, Counters(game, it));
        game.Destroy(it); Settle(game);
        Assert.Equal((Zone.Battlefield, 2, true), (In(game, it), Counters(game, it), Tapped(game, it)));
        Pay(game, it, "{2}");
        Hit(game, Foe(game), it, 5);
        Assert.Equal((3, 0), (Counters(game, it), Damage(game, it)));
        game.Destroy(it); Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Gemstone_Mine_is_spent_after_three_mana(bool emptied)
    {
        var game = Start();
        var it = PlayLand(game, "Gemstone Mine");
        Assert.Equal((3, false), (Counters(game, it, "mining"), Tapped(game, it)));
        if (emptied)
        {
            Count(game, it, "mining", -3);
            Assert.False(Offered(game, it));
            Assert.Equal(Zone.Battlefield, In(game, it));
            return;
        }
        foreach (var (left, color) in new[] { (2, "Blue"), (1, "Black"), (0, "Green") })
        {
            game.Emit(new Untapped(it));
            Of(game).Options.Enqueue(color);
            Assert.Equal(color == "Blue" ? "U" : color[..1], Makes(game, it));
            Settle(game);
            Assert.Equal(left > 0 ? Zone.Battlefield : Zone.Graveyard, In(game, it));
            if (left > 0) Assert.Equal(left, Counters(game, it, "mining"));
        }
    }

    [Fact]
    public void Tome_of_Legends_draws_for_its_page()
    {
        var game = Start();
        var it = Play(game, "Tome of Legends", "{2}");
        Assert.Equal(1, Counters(game, it, "page"));
        Pay(game, it, "{1}{T}");
        Assert.Equal((1, 0), (Hand(game), Counters(game, it, "page")));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it, "{1}"));
    }

    [Theory]
    [InlineData(3, "3/3 Green Creature Ooze")]
    [InlineData(1, "1/1 Green Creature Ooze")]
    public void Ooze_Flux_turns_counters_from_among_your_creatures_into_an_ooze(int removed, string made)
    {
        var game = Start();
        Say(game, "from Mine", removed == 3 ? "2" : "0"); Say(game, "from Other", "1");
        var it = Play(game, "Ooze Flux", "{3}{G}");
        var (a, b, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Count(game, foe, "+1/+1", 5);
        Assert.False(Offered(game, it, "{1}{G}"));
        Count(game, a, "+1/+1", 2); Count(game, b, "+1/+1", 1);
        Pay(game, it, "{1}{G}");
        Assert.Equal((made, 3 - removed, 5), (Made(game), Counters(game, a) + Counters(game, b), Counters(game, foe)));
    }

    [Fact]
    public void Infused_Arrows_spend_x_of_the_counters_its_colors_gave()
    {
        var game = Start(new Do("Foe"));
        var it = As(game, "Infused Arrows", "{W}{U}{B}{B}");
        var foe = Foe(game, 4, 4);
        Assert.Equal(3, Counters(game, it, "charge"));
        UseX(game, it, "{T}", 2);
        Assert.Equal((1, "2/2"), (Counters(game, it, "charge"), PT(game, foe)));
        game.Emit(new Untapped(it));
        UseX(game, it, "{T}", 9);
        Assert.Equal((0, "1/1"), (Counters(game, it, "charge"), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("4/4", PT(game, foe));
    }

    [Fact]
    public void Petalmane_Baku_makes_x_mana_of_one_color_from_its_ki()
    {
        var game = Start(new Do(says: "Red"));
        var it = Play(game, "Petalmane Baku", "{1}{G}");
        Spell(game, "{1}");
        Assert.Equal(0, Counters(game, it, "ki"));
        for (var i = 0; i < 3; i++) Cast(game, Creature("Ghost", type: "Spirit"));
        Assert.Equal(3, Counters(game, it, "ki"));
        UseX(game, it, "{1}", 2, left: 2, settle: false);
        Assert.Equal((1, "RR"), (Counters(game, it, "ki"), Pooled(game)));
    }

    [Theory]
    [InlineData("Golem|Charm", 17, 23, 3)]
    [InlineData("Golem|Mine", 20, 20, 0)]
    [InlineData("Stone|Golem|Mine", 20, 20, 0)]
    [InlineData("Mine|Stone|Charm", 17, 23, 3)]
    [InlineData("Grove|Stone|Charm", 17, 23, 3)]
    public void Baba_Lysaga_wants_three_card_types_among_what_she_sacrifices(string given, int theirs, int yours, int drawn)
    {
        var game = Start();
        var it = Play(game, "Baba Lysaga, Night Witch", "{1}{B}{G}");
        Put(game, Golem(), P0); Mine(game); Stone(game); Charm(game); Put(game, Thing("Grove", "", "Land"), P0);
        Then(game, given);
        Pay(game, it, "{T}");
        Assert.Equal((theirs, yours, drawn), (Life(game, P1), Life(game), Hand(game)));
        Assert.Equal(given.Split('|').Order(), GraveOf(game).Split(','));
    }

    [Fact]
    public void Sidisi_returns_a_creature_card_one_dearer_than_the_creature_sacrificed()
    {
        var game = Start(new Do("Two|Rat"));
        var it = Play(game, "Sidisi, Regent of the Mire", "{1}{B}");
        var (one, two, three) = (Grave(game, Creature("One", cost: "{B}")), Grave(game, Creature("Two", cost: "{1}{B}")), Grave(game, Creature("Three", cost: "{2}{B}")));
        Assert.False(Offered(game, it));
        var rat = Mine(game, name: "Rat", cost: "{B}");
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Graveyard", Zones(game, rat, one, two, three));
        Assert.DoesNotContain("Three", Offer(game, "target") ?? "");
    }

    [Theory]
    [InlineData("Mine")]
    [InlineData("Charm")]
    public void Diversion_Specialist_sacrifices_another_creature_or_enchantment_for_a_card_to_play(string given)
    {
        var game = Start(new Do(given));
        var it = Play(game, "Diversion Specialist", "{3}{R}");
        Assert.True(Has(game, it, "Menace"));
        Stone(game);
        Assert.False(Offered(game, it, "{1}"));
        Mine(game); Charm(game);
        var land = Deck(game, "Island Ox:3")[0];
        Pay(game, it, "{1}");
        Assert.Equal((given, "Island", true), (GraveOf(game), ExileOf(game), CanCast(game, land)));
        Turn(game, P0);
        Assert.False(CanCast(game, land));
    }

    [Fact]
    public void Geralf_stitches_a_flying_zombie_of_the_sacrificed_toughness()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Geralf, Visionary Stitcher", "{2}{U}");
        Token(game, Creature("Tok"));
        Assert.False(Offered(game, it, "{U}"));
        var mine = Mine(game, 1, 5);
        Pay(game, it, "{U}{T}");
        var zombie = Tokens(game).Single(x => x.Card.Name != "Tok").Id;
        Assert.Equal((Zone.Graveyard, "5/5 Blue Creature Zombie", "5/5 Flying"), (In(game, mine), Looks(game, zombie), Is(game, zombie)));
        Assert.False(Has(game, Foe(game, type: "Zombie"), "Flying"));
    }

    [Fact]
    public void Mindslaver_has_you_choose_for_the_player_in_their_next_turn()
    {
        var game = Start(new Do("P1"), new Do("Mine"));
        var it = Play(game, "Mindslaver", "{6}");
        Mine(game, 5, 5); var foe = Foe(game, 1, 1);
        Pay(game, it, "{4}{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Say(game, "target", "Foe");
        Cast(game, "Shock", P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1);
        Cast(game, "Shock", P1);
        Assert.Equal(Zone.Graveyard, In(game, foe));
        Turn(game, P0); Turn(game, P1);
        foe = Foe(game, 1, 1);
        Cast(game, "Shock", P1);
        Assert.Equal(Zone.Battlefield, In(game, foe));
    }

    [Theory]
    [InlineData("Island|Forest", 1, 0)]
    [InlineData("Forest|Island", 0, 2)]
    [InlineData("Sylvan", 0, 0)]
    public void Myriad_Landscape_finds_two_basic_lands_that_share_a_type(string wants, int islands, int forests)
    {
        var game = Start(new Do(wants));
        var it = PlayLand(game, "Myriad Landscape");
        Assert.Equal((true, "C"), (Tapped(game, it), TapsFor(game, it)));
        Top(game, Thing("Sylvan", "", "Land") with { Subtypes = ["Forest"] }); Top(game, "Island");
        var shuffles = Shuffles(game);
        if (wants == "Sylvan") Say(game, "", "Sylvan");
        Pay(game, it, "{2}{T}");
        Assert.Equal((islands, forests, 0, shuffles + 1, Zone.Graveyard), (On(game, "Island"), On(game, "Forest"), On(game, "Sylvan"), Shuffles(game), In(game, it)));
        Assert.All(game.State.Battlefield, x => Assert.True(x.Tapped));
    }

    [Theory]
    [InlineData("Sol Ring", true)]
    [InlineData("Darksteel Citadel", true)]
    [InlineData("Gauntlet of Power", true)]
    [InlineData("Island", true)]
    [InlineData("Stone", false)]
    [InlineData("Wayfarer's Bauble", false)]
    [InlineData("Llanowar Elves", false)]
    [InlineData("Gemstone Mine", false)]
    public void Moonsilver_Key_finds_an_artifact_with_a_mana_ability_or_a_basic_land(string card, bool found)
    {
        var game = Start();
        var it = Play(game, "Moonsilver Key", "{2}");
        Thin(game, 1);
        Top(game, card == "Stone" ? Thing("Stone", "{2}", "Artifact") : Named(card));
        Say(game, "", card);
        Pay(game, it, "{1}{T}");
        Assert.Equal((Zone.Graveyard, found ? card : ""), (In(game, it), HandOf(game)));
    }

    [Fact]
    public void Apprentice_Necromancer_lends_a_creature_till_the_end_step()
    {
        var game = Start(new Do("Ogre|Apprentice Necromancer"));
        var it = Play(game, "Apprentice Necromancer", "{1}{B}");
        Assert.False(Offered(game, it, "{B}"));
        var ogre = Grave(game, Creature("Ogre", 5, 5));
        Pay(game, it, "{B}{T}");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, true), (In(game, it), In(game, ogre), Has(game, ogre, "Haste")));
        Assert.Equal("Ogre", Declare(game, ogre));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, ogre));
    }

    [Theory]
    [InlineData("Stone|Rock", 2)]
    [InlineData("Stone", 1)]
    [InlineData("Nothing", 0)]
    public void Myr_Incubator_makes_a_myr_for_each_artifact_exiled_from_the_library(string wants, int myr)
    {
        var game = Start();
        var it = Play(game, "Myr Incubator", "{6}");
        Deck(game, "Stone:2:Artifact Ox:2 Rock:1:Artifact");
        Say(game, "", wants);
        var shuffles = Shuffles(game);
        Pay(game, it, "{6}{T}");
        Assert.Equal((string.Join(", ", Enumerable.Repeat("1/1 Colorless Artifact Creature Myr", myr)), shuffles + 1), (Made(game), Shuffles(game)));
        Assert.Equal(myr == 0 ? "" : string.Join(",", wants.Split('|').Order()), ExileOf(game));
    }

    [Fact]
    public void Hemlock_Vial_poisons_equipment_and_who_wears_it()
    {
        var game = Start();
        var it = Play(game, "Hemlock Vial", "{1}{B}");
        Assert.Equal((1, 19), (Hand(game), Life(game)));
        var (worn, bare, theirs) = (Mine(game), Mine(game, name: "Bare"), Foe(game));
        var (blade, spare, other) = (Wear(game, "Bonesplitter", worn), Put(game, "Bonesplitter"), Wear(game, "Bonesplitter", theirs, P1));
        Pay(game, it, "{B}{T}");
        Assert.Equal("True,False,False,True,True,False", string.Join(",", new[] { worn, bare, theirs, blade, spare, other }.Select(x => Has(game, x, "Deathtouch"))));
        Assert.Equal(Zone.Graveyard, In(game, it));
        game.Emit(new Attached(spare, bare));
        Assert.False(Has(game, bare, "Deathtouch"));
        Turn(game, P1);
        Assert.False(Has(game, worn, "Deathtouch") || Has(game, blade, "Deathtouch"));
    }

    [Theory]
    [InlineData("", false, 0)]
    [InlineData("Indestructible", false, 3)]
    [InlineData("Indestructible", true, 6)]
    public void Kill_Suit_Cultist_has_the_next_damage_destroy_the_creature_instead(string keywords, bool nextTurn, int damage)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Kill-Suit Cultist", "{R}");
        var foe = Foe(game, 9, 9, keywords: keywords);
        Assert.Equal("Kill-Suit Cultist", AttacksUnbidden(game));
        Pay(game, it, "{B}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        if (nextTurn) Turn(game, P1);
        var source = Mine(game);
        Hit(game, source, foe, 3);
        if (keywords == "") { Assert.Equal(Zone.Graveyard, In(game, foe)); return; }
        Hit(game, source, foe, 3);
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("Tome of Legends", "{1}{T}", true)]
    [InlineData("Wedding Invitation", "{T}", true)]
    [InlineData("Prodigal Sorcerer", "{T}", false)]
    public void Ouphe_Vandals_counter_an_ability_from_an_artifact_and_break_it(string source, string mana, bool artifact)
    {
        var game = Start(new Do("P0"), new Do("P0|Ouphe Vandals"));
        var it = Play(game, "Ouphe Vandals", "{2}{G}");
        var theirs = Enter(game, source, P1);
        if (source == "Tome of Legends") Count(game, theirs, "page", 1);
        var cards = Hand(game, P1);
        Pay(game, theirs, mana, by: P1, settle: false);
        Assert.Equal(artifact, Offered(game, it, "{G}"));
        if (!artifact) return;
        Pay(game, it, "{G}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, cards), (In(game, it), In(game, theirs), Hand(game, P1)));
        Assert.Empty(game.State.Stack);
        Assert.DoesNotContain(game.State.Battlefield, x => x.Controller == P0 && x.Card.Name == "Ouphe Vandals");
    }

    [Theory]
    [InlineData(true, "Angel", "Ox,Rune", 1)]
    [InlineData(false, "", "Forest,Ox,Rune", 0)]
    public void Sacred_Guide_finds_the_next_white_card_and_exiles_what_came_before(bool white, string hand, string exiled, int left)
    {
        var game = Start();
        var it = Play(game, "Sacred Guide", "{W}");
        Thin(game, 1);
        foreach (var id in game.P0().Exile) game.MoveToZone(id, Zone.Command);
        if (white) Top(game, Creature("Angel", cost: "{3}{W}"));
        Deck(game, "Ox:2 Rune:3:Sorcery");
        Pay(game, it, "{1}{W}");
        Assert.Equal((hand, exiled, left, Zone.Graveyard), (HandOf(game), ExileOf(game), Library(game), In(game, it)));
    }

    [Theory]
    [InlineData("taken", 24, 20)]
    [InlineData("refused", 20, 16)]
    [InlineData("blocked", 20, 20)]
    public void Delifs_Cone_gives_life_in_place_of_an_unblocked_attackers_damage(string what, int yours, int theirs)
    {
        var game = Start(new Do("Mine", yes: what != "refused"));
        var it = Play(game, "Delif's Cone", "");
        var (mine, other, foe) = (Mine(game, 4, 4), Mine(game, 1, 1, "Other"), Foe(game));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Graveyard, "Mine,Other"), (In(game, it), Offer(game, "target")));
        Fight(game, [mine], what == "blocked" ? [(foe, mine)] : []);
        Assert.Equal((yours, theirs), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Two|One", "Two,One")]
    [InlineData("One", "One")]
    public void Mirror_of_Fate_makes_a_library_of_your_exiled_cards(string wants, string library)
    {
        var game = Start();
        var it = Play(game, "Mirror of Fate", "{5}");
        Put(game, Creature("One"), P0, Zone.Exile); Put(game, Trick(name: "Two"), P0, Zone.Exile); Put(game, Creature("Theirs"), P1, Zone.Exile);
        var hidden = Put(game, Creature("Hidden"), P0, Zone.Exile);
        game.Emit(new TurnedFace(hidden, FaceDown: true));
        Say(game, "", wants);
        Pay(game, it, "{T}");
        Assert.Equal("One,Two", Offer(game));
        Assert.Equal((library, library.Split(',').Length, 40), (TopOf(game, 9), Library(game), game.P0().Exile.Count(x => game.State.Object(x).Card.Name == "Forest")));
        Assert.Equal(40, Library(game, P1));
    }

    [Theory]
    [InlineData("Vampire", 22)]
    [InlineData("Bear", 20)]
    public void Wedding_Invitation_lets_a_creature_through_and_a_vampire_drink(string type, int life)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Wedding Invitation", "{2}");
        Assert.Equal(1, Hand(game));
        var (mine, foe) = (Mine(game, type: type), Foe(game));
        Pay(game, it, "{T}");
        Assert.Equal(Zone.Graveyard, In(game, it));
        Fight(game, [mine], (foe, mine));
        Assert.Equal((life, 18), (Life(game), Life(game, P1)));
        Turn(game, P0);
        Fight(game, [mine], (foe, mine));
        Assert.Equal((life, 18), (Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData("Darksteel Citadel", true, Zone.Battlefield, 1)]
    [InlineData("Gemstone Mine", true, Zone.Graveyard, 1)]
    [InlineData("Gemstone Mine", false, Zone.Graveyard, 0)]
    public void Ghost_Quarter_destroys_a_land_and_its_controller_may_find_a_basic(string land, bool seeks, Zone zone, int plains)
    {
        var game = Start(new Do(land), new Do(seeks ? "Plains" : "", yes: seeks, few: !seeks));
        var it = PlayLand(game, "Ghost Quarter");
        Assert.Equal("C", TapsFor(game, it));
        var target = Put(game, land, P1);
        Count(game, target, "mining", 3);
        Pay(game, it, "{T}", "destroy");
        Assert.Equal((Zone.Graveyard, zone, plains, 0), (In(game, it), In(game, target), On(game, "Plains", P1), On(game, "Forest")));
        Assert.DoesNotContain(game.State.Battlefield, x => x.Tapped);
    }

    [Theory]
    [InlineData("Enchantment", true, "", 1)]
    [InlineData("Enchantment", false, "", 0)]
    [InlineData("Artifact", true, "", 0)]
    [InlineData("Enchantment", true, "Indestructible", 1)]
    public void Budding_Insurgent_draws_for_a_legendary_enchantment(string type, bool legend, string keywords, int drawn)
    {
        var game = Start(new Do("Relic"));
        var it = Play(game, "Budding Insurgent", "{2}{G}");
        Assert.True(Has(game, it, "Vigilance"));
        Foe(game);
        Assert.False(Offered(game, it));
        var relic = Put(game, Thing("Relic", "{2}", type) with { Supertypes = legend ? ["Legendary"] : [], Keywords = [.. keywords.Split(' ', StringSplitOptions.RemoveEmptyEntries)] }, P1);
        OnlyAsASorcery(game, it, "");
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, keywords == "" ? Zone.Graveyard : Zone.Battlefield, drawn), (In(game, it), In(game, relic), Hand(game)));
    }

    [Theory]
    [InlineData("Mine|Other", 3)]
    [InlineData("Nothing", 1)]
    public void Emrakuls_Evangel_makes_a_horror_for_each_creature_sacrificed(string wants, int made)
    {
        var game = Start();
        var it = Play(game, "Emrakul's Evangel", "{2}{G}");
        Mine(game); Mine(game, name: "Other"); Mine(game, name: "Spawn", type: "Eldrazi");
        Say(game, "", wants);
        Pay(game, it, "{T}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("3/2 Colorless Creature Eldrazi Horror", made)), Made(game));
        Assert.Equal((Zone.Graveyard, "Mine,Other"), (In(game, it), Offer(game)));
    }

    [Fact]
    public void Cryptic_Gateway_lets_in_a_creature_of_a_type_with_each_of_the_two_tapped()
    {
        var game = Start(new Do("One|Two|Elf|Elf Warrior"));
        var it = Play(game, "Cryptic Gateway", "{5}");
        var one = Mine(game, name: "One", type: "Elf Wizard");
        Held(game, Body("Elf", type: "Elf Scout")); Held(game, Body("Warrior", type: "Human Warrior")); var card = Held(game, Body("Elf Warrior", type: "Elf Warrior"));
        Assert.False(Offered(game, it));
        var two = Mine(game, name: "Two", type: "Human Warrior");
        Mine(game, name: "Three", type: "Elf Scout");
        Pay(game, it);
        Assert.Equal(("TT", Zone.Battlefield, "Elf,Warrior"), (Turned(game, one, two), In(game, card), HandOf(game)));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Theory]
    [InlineData("Cleric", "creature", 20)]
    [InlineData("Wizard", "spell", 20)]
    public void Shieldmage_Elder_has_two_clerics_or_two_wizards_stop_a_source(string type, string stops, int life)
    {
        var game = Start(new Do("Foe|Lightning Bolt"), new Do("P0"));
        var it = Play(game, "Shieldmage Elder", "{5}{W}");
        var foe = Foe(game, 3, 3);
        if (stops == "spell") Cast(game, "Lightning Bolt", P1, settle: false);
        Assert.False(Offered(game, it, "", $"target {stops}"));
        var other = Mine(game, type: type);
        Assert.False(Offered(game, it, "", stops == "spell" ? "target creature" : "target spell"));
        Pay(game, it, "", $"target {stops}");
        Assert.Equal("TT", Turned(game, it, other));
        if (stops == "creature") { Hit(game, foe, P0, 3); Hit(game, foe, P0, 3, false); }
        Assert.Equal(life, Life(game));
        if (stops == "spell") Assert.Equal("Lightning Bolt", GraveOf(game, P1));
        Turn(game, P1);
        Hit(game, foe, P0, 3);
        Assert.Equal(17, Life(game));
    }

    [Fact]
    public void Merchants_Dockhand_looks_at_as_many_cards_as_artifacts_it_taps()
    {
        var game = Start(new Do("Stone|Rock|Two"));
        var it = Play(game, "Merchant's Dockhand", "{1}");
        var (a, b, c) = (Stone(game), Stone(game, name: "Rock"), Stone(game, name: "Third"));
        Deck(game, "One:1 Two:2 Three:3");
        Say(game, "Choose X", "2");
        Pay(game, it, "{3}{U}{T}", x: true);
        Assert.Equal(("TTTU", "Two", "Three", "One"), (Turned(game, it, a, b, c), HandOf(game), TopOf(game, 1), Bottoms(game, 1)));
    }

    [Fact]
    public void Veterans_Voice_taps_its_creature_to_cheer_on_another()
    {
        var game = Start(new Do("Mine|Other"));
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        var it = Play(game, "Veteran's Voice", "{R}");
        Assert.Equal("Mine,Other", Offer(game));
        game.Emit(new Tapped(mine));
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(mine));
        Pay(game, it);
        Assert.Equal(("Foe,Other", "TU", "2/2; 4/3"), (Offer(game), Turned(game, mine, other), Is(game, mine, other)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, other));
    }

    [Fact]
    public void Mech_Hangar_drives_a_vehicle_and_pays_for_pilots()
    {
        var game = Start(new Do("Smuggler's Copter"));
        var it = PlayLand(game, "Mech Hangar");
        Assert.Equal((false, true, true), (CanCast0(Creature("Bear", cost: "{G}")), CanCast0(Creature("Pilot", type: "Pilot", cost: "{G}")), CanCast0(Creature("Golem", cost: "{1}"))));
        Assert.False(Offered(game, it, "{3}", "Vehicle becomes"));
        var copter = Put(game, "Smuggler's Copter");
        Stone(game);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, copter));
        Pay(game, it, "{3}{T}", "Vehicle becomes");
        Assert.Equal("3/3 Colorless Artifact Creature Vehicle", Looks(game, copter));
        Turn(game, P1);
        Assert.Equal("Colorless Artifact Vehicle", Looks(game, copter));

        bool CanCast0(CardDefinition card) => Castable(game, Held(game, card), "");
    }

    [Fact]
    public void Rhys_the_Redeemed_makes_an_elf_and_copies_each_creature_token()
    {
        var game = Start();
        var it = As(game, "Rhys the Redeemed", "{W}");
        game.Emit(new SummoningSicknessCleared(P0));
        Pay(game, it, "{2}{G}{T}");
        Assert.Equal("1/1 White Green Creature Elf Warrior", Made(game));
        game.Emit(new Untapped(it));
        Token(game, Thing("Gold", "", "Artifact")); Token(game, Creature("Cat", type: "Cat", cost: "{W}")); Token(game, Creature("Dog"), P1); Mine(game);
        Pay(game, it, "{4}{G}{W}{T}", "for each creature token");
        Assert.Equal((2, 1, 1, 2), (Tokens(game).Count(x => Now(game, x.Id).Subtypes.Contains("Elf")), On(game, "Gold"), On(game, "Dog", P1) + On(game, "Dog"), On(game, "Cat")));
        Assert.Equal(1, On(game, "Mine"));
    }

    /// <summary>This card's name is the one chosen, whatever it is.</summary>
    static void Names(Game game, string name)
    {
        game.CardNamed = x => Trick(name: x);
        Say(game, "Name a", name);
    }

    static int Flips(Game game) => game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "flip");

    [Fact]
    public void Tarnation_Vista_makes_a_mana_for_each_color_among_monocolored_permanents()
    {
        var game = Start(new Do(says: "Red"));
        var it = PlayLand(game, "Tarnation Vista");
        Assert.Equal((true, "R"), (Tapped(game, it), TapsFor(game, it)));
        Mine(game); Mine(game, name: "Second"); Mine(game, name: "Gold", cost: "{W}{U}"); Charm(game); Stone(game); Foe(game, cost: "{B}");
        game.Emit(new Untapped(it));
        Pool(game, "{1}");
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("each color among")), P0);
        Assert.Equal(("WG", true), (Pooled(game), Tapped(game, it)));
        Assert.Empty(game.State.Stack);
    }

    [Fact]
    public void North_Star_lets_one_spell_be_paid_with_any_mana()
    {
        var game = Start();
        var it = Play(game, "North Star", "{4}");
        var (one, two) = (Held(game, Trick("{U}{U}", "Instant", "One")), Held(game, Trick("{B}", "Instant", "Two")));
        Assert.False(For(game, one, "{G}{G}"));
        Pay(game, it, "{4}{T}");
        Assert.True(For(game, two, "{G}"));
        Assert.False(For(game, one, "{G}"));
        As(game, one, "{G}{R}");
        Assert.False(For(game, two, "{G}"));
        Assert.True(For(game, two, "{B}"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}");
        Turn(game, P0);
        Assert.False(For(game, two, "{G}"));
    }

    [Fact]
    public void Bosium_Strip_has_you_cast_instants_and_sorceries_off_the_top_of_your_graveyard()
    {
        var game = Start();
        var it = Play(game, "Bösium Strip", "{3}");
        var under = Grave(game, Trick("{1}", "Instant", "Under")); var body = Grave(game, Bear); var over = Grave(game, Trick("{1}", "Instant", "Over"));
        Assert.False(For(game, over, "{1}"));
        Pay(game, it, "{3}{T}");
        Assert.False(For(game, under, "{1}"));
        As(game, over, "{1}");
        Assert.Equal(Zone.Exile, In(game, over));
        Assert.False(For(game, body, "{1}{G}") || For(game, under, "{1}"));
        game.MoveToZone(body, Zone.Exile);
        As(game, under, "{1}");
        Assert.Equal(Zone.Exile, In(game, under));
        var usual = Spell(game, "{1}");
        Assert.Equal(Zone.Graveyard, In(game, usual));
        Turn(game, P0);
        Assert.False(For(game, usual, "{1}"));
    }

    [Theory]
    [InlineData("Lava Spike", "{2}", "P0", true)]
    [InlineData("Lava Spike", "{2}", "P1", false)]
    [InlineData("Flame Rift", "{4}", "P0", false)]
    public void Reflecting_Mirror_turns_a_spell_aimed_at_you_on_another_player(string spell, string mana, string aim, bool turned)
    {
        var game = Start(new Do("Lava Spike|P1"), new Do(aim));
        var it = Play(game, "Reflecting Mirror", "{4}");
        Turn(game, P1);
        Cast(game, spell, P1, settle: false);
        Assert.Equal(turned, Offered(game, it, mana));
        if (!turned) return;
        Assert.False(Offered(game, it, "{1}"));
        Pool(game, mana);
        game.Take(Abilities(game, it).Single(), P0);
        Assert.Equal((0, true), (game.P0().Pool.Total, Tapped(game, it)));
        Settle(game);
        Assert.Equal("20:17", Lives(game));
    }

    [Theory]
    [InlineData(5, 15, "5/5 Black Creature Minion Phyrexian")]
    [InlineData(0, 20, "")]
    public void Phyrexian_Processor_makes_minions_of_the_life_paid(int paid, int life, string made)
    {
        var game = Start(new Do(number: paid));
        var it = Play(game, "Phyrexian Processor", "{4}");
        Assert.Equal(life, Life(game));
        Pay(game, it, "{4}{T}");
        Assert.Equal(made, Made(game));
    }

    [Fact]
    public void Dulcet_Sirens_lure_a_creature_into_attacking_and_hide_as_a_morph()
    {
        var game = Start(new Do("Foe|Mine|P1"));
        var it = As(game, "Dulcet Sirens", "{3}", "face down");
        Assert.Equal((true, "2/2"), (FaceDown(game, it), PT(game, it)));
        TurnUp(game, it, "{U}");
        Assert.Equal("1/3", PT(game, it));
        game.Emit(new SummoningSicknessCleared(P0));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Pay(game, it, "{U}{T}");
        Assert.Equal("Mine", AttacksUnbidden(game));
        Turn(game, P0);
        Assert.Equal("", AttacksUnbidden(game));
        Assert.DoesNotContain("P0", Offer(game, "opponent") ?? "P1");
    }

    [Theory]
    [InlineData("{G}{W}", "3/3")]
    [InlineData("{1}{G}", "2/2")]
    public void Guildmages_Forum_mana_strengthens_a_multicolored_creature(string cost, string size)
    {
        var game = Start(new Do(says: "Green"));
        var it = PlayLand(game, "Guildmages' Forum");
        Assert.Contains("C", TapsFor(game, it));
        game.Emit(new Untapped(it));
        Pool(game, cost == "{G}{W}" ? "{1}{W}" : "{1}{1}");
        var body = Held(game, Creature("Body", type: "Cat", cost: cost));
        game.Take(Abilities(game, it).Single(x => x.Text.Contains("any color")), P0);
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == body), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, size), (In(game, body), PT(game, body)));
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(3, 1, true)]
    [InlineData(2, 1, false)]
    public void Keeper_of_the_Dead_kills_while_an_opponent_has_two_fewer_creature_cards(int yours, int theirs, bool can)
    {
        var game = Start(new Do("P1|Foe"));
        var it = Play(game, "Keeper of the Dead", "{B}{B}");
        for (var i = 0; i < yours; i++) Grave(game, Bear);
        for (var i = 0; i < theirs; i++) Grave(game, Bear, P1);
        Grave(game, Trick(), P1); Mine(game, name: "Own");
        var (foe, black) = (Foe(game), Foe(game, name: "Dark", cost: "{B}"));
        Assert.Equal(can, Offered(game, it, "{B}"));
        if (!can) return;
        Pay(game, it, "{B}{T}", settle: false);
        game.MoveToZone(game.P0().Graveyard[0], Zone.Exile);
        Settle(game);
        Assert.Equal("Graveyard,Battlefield", Zones(game, foe, black));
        Assert.DoesNotContain("Dark", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().SelectMany(x => x.Candidates).Select(x => Name(game.State, x))));
        Assert.DoesNotContain("Own", string.Join(",", Of(game).Asked.OfType<ChooseTargets>().SelectMany(x => x.Candidates).Select(x => Name(game.State, x))));
    }

    [Theory]
    [InlineData(true, true, true, 0)]
    [InlineData(true, false, true, 1)]
    [InlineData(false, true, true, 1)]
    [InlineData(false, false, true, 0)]
    [InlineData(true, false, false, 0)]
    public void Liars_Pendulum_draws_when_the_opponent_guessed_wrong_and_you_reveal(bool held, bool guess, bool reveals, int drawn)
    {
        var game = Start(new Do("P1", yes: reveals), new Do(yes: guess));
        var it = Play(game, "Liar's Pendulum", "{1}");
        Names(game, "Junk");
        Held(game, Trick(name: held ? "Junk" : "Other"));
        Pay(game, it, "{2}{T}");
        Assert.Equal(1 + drawn, Hand(game));
        Assert.NotEmpty(Of(game, P1).Asked.OfType<YesNo>());
    }

    [Theory]
    [InlineData("Junk", 3, Zone.Graveyard)]
    [InlineData("Other", 0, Zone.Battlefield)]
    public void Diviners_Lockbox_opens_at_the_right_name(string named, int drawn, Zone zone)
    {
        var game = Start();
        var it = Play(game, "Diviner's Lockbox", "{4}");
        var top = Top(game, Trick(name: "Junk"));
        Names(game, named);
        OnlyAsASorcery(game, it, "{1}{T}");
        Pay(game, it, "{1}{T}");
        Assert.Equal((drawn, zone, drawn == 0 ? Zone.Library : Zone.Hand), (Hand(game), In(game, it), In(game, top)));
        Assert.Contains(top, game.Log.OfType<Revealed>().SelectMany(x => x.Objects));
    }

    [Theory]
    [InlineData(4, "Junk,Junk", "Other,Other")]
    [InlineData(2, null, null)]
    [InlineData(0, "", "Junk,Junk,Other,Other")]
    public void Nebuchadnezzar_makes_them_discard_the_named_cards_among_x_revealed(int x, string gone, string kept)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Nebuchadnezzar", "{3}{U}{B}");
        foreach (var name in new[] { "Junk", "Junk", "Other", "Other" }) Junk(game, P1, name);
        Names(game, "Junk");
        Turn(game, P1);
        Assert.False(Offered(game, it, "{4}"));
        Turn(game, P0);
        UseX(game, it, x == 0 ? "" : $"{{{x}}}", x);
        var seen = game.Log.OfType<Revealed>().SelectMany(c => c.Objects).Select(c => game.State.Object(c).Card.Name).ToList();
        Assert.Equal(x, seen.Count);
        Assert.Equal(gone ?? string.Join(",", seen.Where(c => c == "Junk")), GraveOf(game, P1));
        if (kept is not null) Assert.Equal(kept, HandOf(game, P1));
    }

    [Theory]
    [InlineData("2", "White", 1)]
    [InlineData("1", "White", 0)]
    [InlineData("3", "White", 0)]
    [InlineData("1", "Blue", 1)]
    public void Scrying_Glass_draws_for_the_exact_number_of_a_color(string number, string color, int drawn)
    {
        var game = Start(new Do("P1", number: int.Parse(number), says: color));
        var it = Play(game, "Scrying Glass", "{2}");
        Held(game, Trick("{W}"), P1); Held(game, Trick("{W}{U}"), P1); Held(game, Trick("{3}"), P1);
        Pay(game, it, "{3}{T}");
        Assert.Equal(drawn, Hand(game));
        Assert.Equal(1, Of(game).Asked.OfType<ChooseNumber>().Last().Min);
        Assert.Equal(3, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count());
    }

    [Theory]
    [InlineData("W", 0, "Battlefield,Graveyard")]
    [InlineData("L", 0, "Graveyard,Battlefield")]
    [InlineData("LW", 1, "Battlefield,Graveyard")]
    [InlineData("LLL", 2, "Graveyard,Battlefield")]
    public void Crooked_Scales_flip_again_for_three(string coins, int payments, string zones)
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Crooked Scales", "{4}");
        var mine = Mine(game);
        Assert.False(Offered(game, it, "{4}"));
        var foe = Foe(game);
        Toss(game, coins);
        Pay(game, it, "{4}{T}", settle: false);
        Pool(game, payments == 0 ? "{2}" : $"{{{3 * payments}}}");
        Settle(game);
        Assert.Equal((zones, payments == 0 ? 2 : 0, coins.Length), (Zones(game, mine, foe), game.P0().Pool.Total, Flips(game)));
    }

    [Theory]
    [InlineData(2, 2)]
    [InlineData(0, 0)]
    public void Sequence_Engine_grows_a_fractal_by_the_card_it_exiles(int x, int counters)
    {
        var game = Start(new Do("Foe|Zero"));
        var it = Play(game, "Sequence Engine", "{2}{G}");
        Grave(game, Creature("Foe"), P1); Grave(game, Creature("Zero", cost: "{0}")); Grave(game, Creature("Three", cost: "{3}")); Grave(game, Trick("{2}", name: "Spell"));
        OnlyAsASorcery(game, it, "{2}{T}");
        UseX(game, it, x == 0 ? "{T}" : "{2}{T}", x);
        var made = game.Log.OfType<ObjectCreated>().Last(c => c.Object.Card.IsToken).Object;
        Assert.Equal((x == 0 ? "Zero" : "", x == 0 ? "" : "Foe"), (ExileOf(game), ExileOf(game, P1)));
        if (x == 0) Assert.Empty(Tokens(game));
        else Assert.Equal(("2/2 Blue Green Creature Fractal", counters), (Made(game), Counters(game, made.Id)));
    }

    [Fact]
    public void Evolution_Vat_taps_a_creature_and_teaches_it_to_double()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Evolution Vat", "{3}");
        var mine = Mine(game);
        Pay(game, it, "{3}{T}");
        Assert.Equal((true, 1), (Tapped(game, mine), Counters(game, mine)));
        Count(game, mine, "+1/+1", 2);
        Pay(game, mine, "{2}{G}{U}");
        Assert.Equal((6, "8/8"), (Counters(game, mine), PT(game, mine)));
        Turn(game, P0);
        Assert.False(Offered(game, mine, "{2}{G}{U}"));
    }

    [Fact]
    public void Kry_Shield_stays_a_creatures_hand_and_hardens_it_by_its_mana_value()
    {
        var game = Start(new Do("Mine|Foe"));
        var it = Play(game, "Kry Shield", "{2}");
        var (mine, other, foe) = (Mine(game, 3, 3, cost: "{2}{G}{G}"), Mine(game, name: "Other"), Foe(game, 3, 9));
        Pay(game, it, "{2}{T}");
        Assert.Equal(("Mine,Other", "3/7"), (Offer(game, "target") ?? Offer(game), PT(game, mine)));
        Hit(game, mine, P1, 3); Hit(game, mine, foe, 3); Hit(game, other, P1, 1); Hit(game, foe, mine, 4);
        Assert.Equal((19, 0, 4), (Life(game, P1), Damage(game, foe), Damage(game, mine)));
        Turn(game, P1);
        Hit(game, mine, P1, 3);
        Assert.Equal((16, "3/3"), (Life(game, P1), PT(game, mine)));
    }

    [Theory]
    [InlineData("", "First,Second")]
    [InlineData("{1}", "Second")]
    [InlineData("{2}", "")]
    public void Tidal_Flats_gives_first_strike_against_each_ground_attacker_not_paid_for(string pool, string struck)
    {
        var game = Start(new Do(), new Do());
        var it = Play(game, "Tidal Flats", "{U}");
        var (first, second, idle) = (Mine(game, name: "First"), Mine(game, name: "Second"), Mine(game, name: "Idle"));
        var (a, b, c) = (Foe(game, name: "A"), Foe(game, name: "B"), Foe(game, name: "C", keywords: "Flying"));
        var third = Mine(game, name: "Third", keywords: "Reach");
        Turn(game, P1);
        Declare(game, a, b, c);
        Assert.Equal("First,Second,Third", Blocks(game, (first, a), (second, b), (third, c)));
        Pay(game, it, "{U}{U}", settle: false);
        Pool(game, pool, P1);
        Settle(game);
        Assert.Equal(struck, string.Join(",", new[] { first, second, third, idle }.Where(x => Has(game, x, "FirstStrike")).Select(x => game.State.Object(x).Card.Name)));
        Assert.Equal(0, game.State.Player(P1).Pool.Total);
        Turn(game, P0);
        Assert.False(Has(game, first, "FirstStrike") || Has(game, second, "FirstStrike"));
    }

    [Fact]
    public void Rainbow_Knights_are_kept_from_a_random_color_and_grow_by_chance()
    {
        var game = Start();
        var it = Play(game, "Rainbow Knights", "{W}{W}");
        var shielded = Colors.All.Where(x => !Targetable(x)).ToList();
        Assert.Single(shielded);
        Turn(game, P1); Turn(game, P0);
        Assert.False(Targetable(shielded[0]));
        Pay(game, it, "{1}", "first strike");
        Assert.True(Has(game, it, "FirstStrike"));
        var gains = new HashSet<int>();
        for (var i = 0; i < 30; i++)
        {
            var before = Now(game, it).Power;
            Pay(game, it, "{W}{W}", "random");
            gains.Add(Now(game, it).Power - before);
        }
        Assert.Equal([0, 1, 2], gains.Order());
        Turn(game, P1);
        Assert.Equal(("2/1", false), (PT(game, it), Has(game, it, "FirstStrike")));

        bool Targetable(Color color)
        {
            var spell = Held(game, Named("Giant Growth") with { ManaCost = ManaCost.Parse(ManaCost.Symbol(color) is var s && s.StartsWith('{') ? s : $"{{{s}}}"), Colors = [color] });
            Mana(game);
            game.Emit(new PriorityGiven(P0));
            var can = game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == spell);
            game.MoveToZone(spell, Zone.Exile);
            return can;
        }
    }

    [Fact]
    public void Havengul_Lich_casts_a_dead_creature_and_learns_its_abilities()
    {
        var game = Start(new Do("Prodigal Sorcerer|P1"));
        var it = Play(game, "Havengul Lich", "{3}{U}{B}");
        var (sorcerer, other) = (Grave(game, "Prodigal Sorcerer", P1), Grave(game, Bear, P1));
        Assert.False(For(game, sorcerer, "{2}{U}"));
        Pay(game, it, "{1}");
        Assert.DoesNotContain(Abilities(game, it), x => x.Text.Contains("damage"));
        Assert.False(For(game, other, "{1}{G}"));
        As(game, sorcerer, "{2}{U}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Pay(game, it, "{T}", "damage", settle: false);
        ResolveTop(game);
        Assert.Equal((19, Zone.Stack), (Life(game, P1), In(game, sorcerer)));
        Settle(game);
        Assert.Equal((Zone.Battlefield, P0), (In(game, sorcerer), Whose(game, sorcerer)));
        Turn(game, P0);
        Assert.False(Offered(game, it, "", "damage"));
    }

    [Fact]
    public void Haunted_Screen_gives_mana_and_once_comes_alive()
    {
        var game = Start();
        var it = Play(game, "Haunted Screen", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        foreach (var (color, life) in new[] { (Color.Black, 20), (Color.Red, 19) })
        {
            game.Emit(new Untapped(it));
            Pool(game, "");
            game.TapsForManaByHand = [P0];
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).OfType<TapForMana>().Single(x => x.Source == it && x.Color == color), P0);
            game.TapsForManaByHand = [];
            Assert.Equal((life, true, ManaCost.Symbol(color)), (Life(game), Tapped(game, it), Pooled(game)));
        }
        Pay(game, it, "{7}");
        Assert.Equal(("7/7 Colorless Artifact Creature Spirit", 7), (Looks(game, it), Counters(game, it)));
        Turn(game, P1); Turn(game, P0);
        Assert.Equal("7/7", PT(game, it));
        Assert.False(Offered(game, it, "{7}", "seven"));
    }

    [Fact]
    public void Hall_of_Echoes_copies_a_creature_even_a_legend_for_the_turn()
    {
        var game = Start(new Do("Geralf, Visionary Stitcher|Hall of Echoes"));
        var it = PlayLand(game, "Hall of Echoes");
        Assert.Equal("C", TapsFor(game, it));
        game.Emit(new Tapped(it));
        var geralf = Put(game, "Geralf, Visionary Stitcher");
        Pay(game, it, "{5}", "copy");
        Assert.Equal(("1/4", 2, Zone.Battlefield), (PT(game, it), On(game, "Geralf, Visionary Stitcher"), In(game, geralf)));
        Assert.DoesNotContain("Land", Now(game, it).Types);
        Turn(game, P1);
        Settle(game);
        Assert.Equal(("Colorless Land", Zone.Battlefield, Zone.Battlefield), (Looks(game, it), In(game, it), In(game, geralf)));
        var twin = Put(game, "Geralf, Visionary Stitcher");
        Settle(game);
        Assert.Equal(1, new[] { twin, geralf }.Count(x => In(game, x) == Zone.Battlefield));
    }

    [Theory]
    [InlineData("Mine", false)]
    [InlineData("Rotting Rats", true)]
    public void Meticulous_Excavation_digs_up_a_permanent_even_an_unearthed_one(string card, bool unearthed)
    {
        var game = Start(new Do(card));
        var it = Play(game, "Meticulous Excavation", "{W}");
        var mine = unearthed ? Grave(game, card) : Mine(game);
        if (unearthed) { Foe(game); Pay(game, mine, "{1}{B}"); }
        Turn(game, P1);
        Assert.False(Offered(game, it, "{2}{W}"));
        Turn(game, P0);
        if (unearthed) Assert.Equal(Zone.Battlefield, In(game, mine));
        Pay(game, it, "{2}{W}");
        Assert.Equal(Zone.Hand, In(game, mine));
        Assert.Equal(unearthed, game.Log.OfType<ZoneMoved>().Any(x => x.Object == mine && x.To == Zone.Exile));
    }

    [Theory]
    [InlineData("Shivan Dragon", true)]
    [InlineData("Nothing", false)]
    public void Scion_of_the_Ur_Dragon_turns_into_a_dragon_it_buries(string card, bool found)
    {
        var game = Start();
        var it = Play(game, "Scion of the Ur-Dragon", "{W}{U}{B}{R}{G}");
        var (dragon, other) = (Top(game, "Shivan Dragon"), Top(game, Body("Ox", type: "Ox")));
        Say(game, "", card);
        var shuffles = Shuffles(game);
        Pay(game, it, "{2}");
        Assert.Equal((found ? Zone.Graveyard : Zone.Library, Zone.Library, shuffles + 1), (In(game, dragon), In(game, other), Shuffles(game)));
        Assert.Equal(found ? "5/5 Red Creature Dragon" : "4/4 White Blue Black Red Green Creature Avatar Dragon", Looks(game, it));
        if (!found) return;
        game.MoveToZone(dragon, Zone.Exile);
        Pay(game, it, "{R}");
        Assert.Equal("6/5", PT(game, it));
        Assert.False(Offered(game, it, "{2}"));
        Turn(game, P0);
        Assert.Equal("4/4 Flying", Is(game, it));
    }

    [Theory]
    [InlineData("attacks")]
    [InlineData("blocks")]
    [InlineData("idle")]
    public void Vortex_Elemental_sweeps_its_opponent_in_combat_into_the_library(string how)
    {
        var game = Start();
        var it = Play(game, "Vortex Elemental", "{U}");
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        if (how == "blocks") Turn(game, P1);
        if (how == "attacks") { Declare(game, it); Blocks(game, (foe, it)); }
        if (how == "blocks") { Declare(game, foe, other); Blocks(game, (it, foe)); }
        var (mine, theirs) = (Shuffles(game), Shuffles(game, P1));
        Pay(game, it, "{U}");
        Assert.Equal((Zone.Library, how == "idle" ? Zone.Battlefield : Zone.Library, Zone.Battlefield), (In(game, it), In(game, foe), In(game, other)));
        Assert.Equal((mine + 1, how == "idle" ? theirs : theirs + 1), (Shuffles(game), Shuffles(game, P1)));
    }

    [Fact]
    public void Vortex_Elemental_draws_a_block()
    {
        var game = Start(new Do("Foe"), new Do());
        var it = Put(game, "Vortex Elemental");
        var (foe, mine) = (Foe(game), Mine(game));
        Pay(game, it, "{3}{U}{U}", "blocks this creature");
        Declare(game, it, mine);
        Assert.Equal("Foe", Blocks(game));
        Assert.Equal(it, game.State.Object(foe).Blocking);
    }

    [Fact]
    public void Muse_Vessel_holds_their_cards_for_you_to_play()
    {
        var game = Start(new Do("P1|Spell"), new Do("Land"));
        var it = Play(game, "Muse Vessel", "{4}");
        var (land, spell) = (Held(game, Thing("Land", "", "Land"), P1), Held(game, Trick("{2}", name: "Spell"), P1));
        Put(game, Trick("{2}", name: "Stray"), P1, Zone.Exile);
        OnlyAsASorcery(game, it, "{3}{T}", "exiles a card");
        Pay(game, it, "{3}{T}", "exiles a card");
        Assert.Equal((Zone.Exile, Zone.Hand), (In(game, land), In(game, spell)));
        game.Emit(new Untapped(it));
        Pay(game, it, "{3}{T}", "exiles a card");
        Assert.False(CanCast(game, land) || CanCast(game, spell));
        Pay(game, it, "{1}", "choose a card");
        Assert.Equal("Land,Spell", Offer(game));
        Assert.False(CanCast(game, land));
        As(game, spell, "{2}");
        Assert.Equal(Zone.Graveyard, In(game, spell));
        Pay(game, it, "{1}", "choose a card");
        Assert.True(CanCast(game, land));
        Turn(game, P0);
        Assert.False(CanCast(game, land));
    }

    [Theory]
    [InlineData("Island", "-2/4")]
    [InlineData("Ox:3", "4/4")]
    public void Chaos_Harlequin_lives_by_the_card_on_top(string top, string size)
    {
        var game = Start();
        var it = Play(game, "Chaos Harlequin", "{2}{R}{R}");
        var card = Deck(game, top)[0];
        Pay(game, it, "{R}");
        Assert.Equal((Zone.Exile, size), (In(game, card), PT(game, it)));
        Turn(game, P1);
        Assert.Equal("2/4", PT(game, it));
    }

    [Fact]
    public void Goblin_Ski_Patrol_flies_once_from_a_snow_mountain()
    {
        var game = Start();
        var it = Play(game, "Goblin Ski Patrol", "{1}{R}");
        Tire(game, Put(game, "Mountain"), Put(game, "Snow-Covered Forest"));
        Assert.False(Offered(game, it, "{1}{R}"));
        Tire(game, Put(game, "Snow-Covered Mountain"));
        Pay(game, it, "{1}{R}");
        Assert.Equal("3/1 Flying", Is(game, it));
        Assert.False(Offered(game, it, "{1}{R}"));
        Begin(game, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("W", Zone.Battlefield)]
    [InlineData("L", Zone.Graveyard)]
    public void Goblin_Kites_carry_a_small_creature_and_may_drop_it(string coin, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Goblin Kites", "{1}{R}");
        Mine(game, 3, 3, "Large"); Foe(game);
        Assert.False(Offered(game, it, "{R}"));
        var mine = Mine(game, 5, 2);
        Pay(game, it, "{R}");
        Assert.True(Has(game, mine, "Flying"));
        Assert.Equal(0, Flips(game));
        Toss(game, coin);
        Begin(game, Step.End);
        Assert.Equal(zone, In(game, mine));
        if (coin == "L") return;
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Fact]
    public void Venom_feeds_a_symbiote_by_the_toughness_of_the_card_exiled()
    {
        var game = Start(new Do("Corpse|Spawn"));
        var it = Play(game, "Venom, Deadly Devourer", "{2}{B}{G}");
        Assert.Equal("4/4 Menace,Vigilance", Is(game, it));
        var (corpse, spawn) = (Grave(game, Creature("Corpse", 1, 5), P1), Mine(game, name: "Spawn", type: "Symbiote"));
        Mine(game); Grave(game, Trick());
        Pay(game, it, "{3}");
        Assert.Equal((Zone.Exile, 5, 0), (In(game, corpse), Counters(game, spawn), Counters(game, it)));
        Assert.True(Offers(game, "Spawn,Venom, Deadly Devourer"));
    }

    [Theory]
    [InlineData(5, 3, "4/1", 0)]
    [InlineData(2, 2, "3/1", 1)]
    public void Hex_Parasite_grows_only_by_the_counters_it_removed(int x, int removed, string size, int left)
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Hex Parasite", "{1}");
        var foe = Foe(game);
        Count(game, foe, "+1/+1", 3);
        UseX(game, it, $"{{{x}}}{{B}}", x);
        Assert.Equal((size, left), (PT(game, it), Counters(game, foe)));
        Assert.Equal(3 - removed, left);
        Turn(game, P1);
        Assert.Equal("1/1", PT(game, it));
        Pool(game, "{1}");
        Say(game, "Choose X", "1");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal(18, Life(game));
    }

    [Theory]
    [InlineData("gain", 23)]
    [InlineData("prevent", 20)]
    public void Atalya_shields_or_heals_for_x_white_mana(string mode, int life)
    {
        var game = Start(new Do("Mine", says: mode));
        var it = Play(game, "Atalya, Samite Master", "{3}{W}{W}");
        var (mine, foe) = (Mine(game, 2, 9), Foe(game));
        Say(game, "Choose X", "9");
        Pool(game, "{W}{W}{W}{G}{2}");
        game.Take(Abilities(game, it).First(x => x.Text.Contains(mode, StringComparison.OrdinalIgnoreCase) || x.Text.Contains("choose one", StringComparison.OrdinalIgnoreCase)), P0);
        Settle(game);
        Assert.Equal((true, 3, life), (Tapped(game, it), game.P0().Pool.Total, Life(game)));
        Hit(game, foe, mine, 4);
        Assert.Equal(mode == "gain" ? 4 : 1, Damage(game, mine));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(0)]
    public void Goblin_Polka_Band_taps_as_many_random_creatures_as_it_pays_red(int targets)
    {
        var game = Start();
        var it = Play(game, "Goblin Polka Band", "{R}{R}");
        var all = new[] { Foe(game, type: "Goblin"), Foe(game, type: "Goblin"), Foe(game, name: "Cat", type: "Cat") };
        Pool(game, "{2}" + string.Concat(Enumerable.Repeat("{R}", targets)));
        Say(game, "", targets.ToString());
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((0, true), (game.P0().Pool.Total, Tapped(game, it)));
        var danced = all.Append(it).Where(x => Tapped(game, x) && x != it).ToList();
        Assert.InRange(danced.Count, Math.Max(0, targets - 1), targets);
        foreach (var x in all) game.Emit(new Tapped(x));
        Turn(game, P1, Step.Untap);
        Assert.Equal(all.Where(x => !danced.Contains(x) || x == all[2]), all.Where(x => !Tapped(game, x)));
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.DoesNotContain(all, x => Tapped(game, x));
    }

    [Fact]
    public void Progenitors_Icon_gives_the_next_spell_of_its_type_flash()
    {
        var game = Start(new Do(says: "Elf"));
        var it = Play(game, "Progenitor's Icon", "{3}");
        Assert.Equal("BGRUW", TapsFor(game, it));
        game.Emit(new Untapped(it));
        var (one, two, bear) = (Held(game, Creature("One", type: "Elf")), Held(game, Creature("Two", type: "Elf")), Held(game, Bear));
        Turn(game, P1);
        Assert.False(For(game, one, "{1}{G}"));
        Pay(game, it, "{T}", "flash");
        Assert.True(For(game, one, "{1}{G}"));
        Assert.False(For(game, bear, "{1}{G}"));
        As(game, one, "{1}{G}");
        Assert.False(For(game, two, "{1}{G}"));
    }

    [Theory]
    [InlineData("remove", true, 3)]
    [InlineData("put", true, 5)]
    [InlineData("put", false, 4)]
    public void Jhoiras_Timebug_hastens_or_delays_a_suspended_card(string says, bool yes, int counters)
    {
        var game = Start(new Do("Ancestral Vision|Theirs", says: says, yes: yes));
        var it = Play(game, "Jhoira's Timebug", "{2}");
        var vision = As(game, "Ancestral Vision", "{U}", "suspend");
        Put(game, Creature("Theirs"), P1, Zone.Exile);
        var mine = Mine(game);
        Assert.Equal(4, Counters(game, vision, "time"));
        Pay(game, it, "{T}");
        Assert.Equal((counters, 0), (Counters(game, vision, "time"), Counters(game, mine, "time")));
        Assert.True(Offers(game, "Ancestral Vision,Jhoira's Timebug,Mine"));
    }

    [Fact]
    public void Jhoiras_Timebug_does_nothing_to_a_permanent_without_a_time_counter()
    {
        var game = Start(new Do("Mine", says: "put"));
        var it = Put(game, "Jhoira's Timebug");
        var mine = Mine(game);
        Pay(game, it, "{T}");
        Assert.Equal(0, Counters(game, mine, "time"));
        Count(game, mine, "time", 1);
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Assert.Equal(2, Counters(game, mine, "time"));
    }

    [Fact]
    public void Izzet_Staticaster_hits_every_creature_of_the_name()
    {
        var game = Start(new Do("Foe"));
        Turn(game, P1);
        var it = Play(game, "Izzet Staticaster", "{1}{U}{R}");
        Assert.Equal("0/3 Flash,Haste", Is(game, it));
        var hit = new[] { Foe(game, 1, 5), Foe(game, 1, 5, keywords: "Hexproof"), Mine(game, 1, 5, "Foe") };
        var other = Foe(game, name: "Other");
        Pay(game, it, "{T}");
        Assert.Equal("1,1,1,0", string.Join(",", hit.Append(other).Select(x => Damage(game, x))));
    }

    [Fact]
    public void Scroll_of_Fate_manifests_a_card_from_the_hand()
    {
        var game = Start(new Do("Ogre"));
        var it = Play(game, "Scroll of Fate", "{3}");
        var (ogre, rune) = (Held(game, Creature("Ogre", 5, 5, cost: "{3}{R}")), Held(game, Trick("{1}")));
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Battlefield, true, "2/2"), (In(game, ogre), FaceDown(game, ogre), PT(game, ogre)));
        TurnUp(game, ogre, "{3}{R}");
        Assert.Equal("5/5", PT(game, ogre));
        game.Emit(new Untapped(it));
        Say(game, "", "Trick");
        Pay(game, it, "{T}");
        Assert.Equal((true, "2/2", false), (FaceDown(game, rune), PT(game, rune), CanTurnUp(game, rune, "{1}")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Preacher_wins_over_a_creature_of_the_opponents_choice_while_tapped(bool untappedFirst)
    {
        var game = Start(new Do("P1|Strong", no: "untap"), new Do("Weak"));
        var it = Play(game, "Preacher", "{1}{W}{W}");
        Assert.False(Offered(game, it));
        var (strong, weak) = (Foe(game, 5, 5, "Strong"), Foe(game, 1, 1, "Weak"));
        Mine(game);
        Pay(game, it, "{T}", settle: false);
        if (untappedFirst) { game.Emit(new Untapped(it)); game.Emit(new Tapped(it)); }
        Settle(game);
        Assert.Equal((P1, untappedFirst ? P1 : P0), (Whose(game, strong), Whose(game, weak)));
        if (untappedFirst) return;
        Turn(game, P1, Step.Untap); Turn(game, P0, Step.Untap);
        Assert.Equal((true, P0), (Tapped(game, it), Whose(game, weak)));
        game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal(P1, Whose(game, weak));
    }

    [Fact]
    public void Kaza_makes_the_next_instant_or_sorcery_cheaper_by_the_wizards_you_control()
    {
        var game = Start();
        var it = Play(game, "Kaza, Roil Chaser", "{U}{R}");
        Assert.Equal("1/2 Flying,Haste", Is(game, it));
        Mine(game, type: "Wizard"); Foe(game, type: "Wizard");
        var (one, two, body) = (Held(game, Trick("{3}{U}", name: "One")), Held(game, Trick("{3}{U}", name: "Two")), Held(game, Creature("Body", cost: "{3}{U}")));
        Pay(game, it, "{T}", settle: false);
        var third = Mine(game, type: "Wizard");
        Settle(game);
        game.MoveToZone(third, Zone.Graveyard);
        Assert.False(For(game, body, "{2}{U}") || For(game, one, "{1}") || For(game, one, "{3}"));
        As(game, one, "{U}");
        Assert.False(For(game, two, "{2}{U}"));
        game.Emit(new Untapped(it));
        Pay(game, it, "{T}");
        Turn(game, P0);
        Assert.False(For(game, two, "{2}{U}"));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("Mine")]
    public void Tornellan_Protector_prevents_one_to_three_of_each_damage(string target)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Tornellan Protector", "{2}{W}");
        var (mine, foe) = (Mine(game, 1, 200), Foe(game));
        game.ChangeLife(P0, 200, "test");
        Pay(game, it, "{T}");
        var dealt = new HashSet<int>();
        int Hurt() => target == "P0" ? -Life(game) : Damage(game, mine);
        for (var i = 0; i < 40; i++)
        {
            var before = Hurt();
            if (target == "P0") Hit(game, foe, P0, 4); else Hit(game, foe, mine, 4);
            dealt.Add(Hurt() - before);
        }
        Assert.Equal([1, 2, 3], dealt.Order());
        Turn(game, P1);
        var last = Hurt();
        if (target == "P0") Hit(game, foe, P0, 4); else Hit(game, foe, mine, 4);
        Assert.Equal(4, Hurt() - last);
    }

    [Fact]
    public void Cavern_of_Souls_has_a_creature_of_its_type_past_any_counterspell()
    {
        var game = Start(new Do(says: "Elf"), new Do("Elf|Plain"));
        var it = PlayLand(game, "Cavern of Souls");
        ObjectId Card(string name, string type, string cost) => Held(game, Creature(name, type: type, cost: cost));
        var (elf, bear, golem) = (Card("Elf", "Elf", "{G}"), Card("Bear", "Bear", "{G}"), Card("Golem", "Golem", "{1}"));
        Assert.Equal((true, false, true), (Castable(game, elf, ""), Castable(game, bear, ""), Castable(game, golem, "")));
        Assert.False(Castable(game, Held(game, Trick("{G}")), ""));
        As(game, elf, "", settle: false);
        Assert.True(Tapped(game, it));
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, elf));
        var plain = As(game, Creature("Plain", type: "Elf", cost: "{G}"), "{G}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(Zone.Graveyard, In(game, plain));
    }

    [Fact]
    public void Xu_Ifit_raises_a_creature_as_a_skeleton_without_abilities()
    {
        var game = Start(new Do("Mulldrifter"));
        var it = Play(game, "Xu-Ifit, Osteoharmonist", "{1}{B}{B}");
        Grave(game, Creature("Theirs"), P1);
        Assert.False(Offered(game, it));
        var dead = Grave(game, "Mulldrifter");
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal(("2/2 Blue Creature Elemental Skeleton", "2/2", 0), (Looks(game, dead), Is(game, dead), Hand(game)));
        Turn(game, P0);
        Assert.Equal("2/2 Blue Creature Elemental Skeleton", Looks(game, dead));
        Assert.False(Has(game, dead, "Flying"));
    }

    [Fact]
    public void Rakdos_Augermage_has_each_player_choose_what_the_other_discards()
    {
        var game = Start(new Do("P1|Theirs B"), new Do("Mine B"));
        var it = Play(game, "Rakdos Augermage", "{B}{B}{R}");
        Assert.True(Has(game, it, "FirstStrike"));
        Junk(game, name: "Mine A"); Junk(game, name: "Mine B"); Junk(game, P1, "Theirs A"); Junk(game, P1, "Theirs B");
        OnlyAsASorcery(game, it, "{T}");
        Pay(game, it, "{T}");
        Assert.Equal(("Mine A", "Theirs A", "Mine B", "Theirs B"), (HandOf(game), HandOf(game, P1), GraveOf(game), GraveOf(game, P1)));
        Assert.Equal(4, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count());
    }

    [Theory]
    [InlineData("P1", "Crown of Empires|Throne of Empires", 3)]
    [InlineData("Walker", "Crown of Empires|Throne of Empires", 3)]
    [InlineData("P1", "Crown of Empires", 1)]
    [InlineData("Walker", "Throne of Empires", 1)]
    public void Scepter_of_Empires_hits_for_three_with_the_crown_and_the_throne(string target, string regalia, int damage)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Scepter of Empires", "{3}");
        foreach (var name in regalia.Split('|')) Put(game, name);
        if (damage == 1) { Put(game, "Crown of Empires", P1); Put(game, "Throne of Empires", P1); }
        var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 5 }, P1);
        Settle(game); Foe(game);
        Pay(game, it, "{T}");
        Assert.Equal(target == "P1" ? (20 - damage, 5) : (20, 5 - damage), (Life(game, P1), Counters(game, walker, "loyalty")));
        Assert.Equal("P0,P1,Walker", Offer(game));
    }

    [Theory]
    [InlineData("Island", 21)]
    [InlineData("Ox:2", 20)]
    public void Scrib_Nibblers_gnaw_at_a_library_and_untap_for_your_lands(string top, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Scrib Nibblers", "{2}{B}");
        var card = Deck(game, top, P1)[0];
        Pay(game, it, "{T}");
        Assert.Equal((Zone.Exile, life, 20), (In(game, card), Life(game), Life(game, P1)));
        Enter(game, "Plains", P1);
        Assert.True(Tapped(game, it));
        PlayLand(game, "Swamp");
        Assert.False(Tapped(game, it));
    }

    [Theory]
    [InlineData("W", 1, Zone.Battlefield)]
    [InlineData("L", 0, Zone.Graveyard)]
    public void Goblin_Artisans_gamble_with_your_artifact_spell(string coin, int drawn, Zone zone)
    {
        var game = Start(new Do("Stone"));
        var it = Play(game, "Goblin Artisans", "{R}");
        var second = Put(game, "Goblin Artisans");
        Assert.False(Offered(game, it));
        var stone = As(game, Thing("Stone", "{2}", "Artifact"), "{2}", settle: false);
        Toss(game, coin);
        Pay(game, it, "{T}", settle: false);
        Assert.False(Offered(game, second));
        Settle(game);
        Assert.Equal((drawn, zone), (Hand(game), In(game, stone)));
    }

    [Fact]
    public void Living_Inferno_divides_its_power_and_is_hit_back_by_each()
    {
        var game = Start(new Do("Foe|Other"));
        var it = Play(game, "Living Inferno", "{6}{R}{R}");
        var (foe, other, third) = (Foe(game, 1, 9), Foe(game, 2, 9, "Other"), Foe(game, 1, 9, "Third"));
        Say(game, "left to Foe", "6"); Say(game, "left to Other", "2");
        Pay(game, it, "{T}", settle: false);
        Count(game, it, "+1/+1", 1);
        Assert.Equal((6, 2, 0, 3), (Damage(game, foe), Damage(game, other), Damage(game, third), Damage(game, it)));
    }

    [Fact]
    public void Diaochan_has_the_opponent_choose_too()
    {
        var game = Start(new Do("Foe|Mine"), new Do("Mine"));
        var it = Play(game, "Diaochan, Artful Beauty", "{3}{R}");
        var (mine, other, foe) = (Mine(game), Mine(game, name: "Other"), Foe(game));
        Turn(game, P1);
        Assert.False(Offered(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.True(Offered(game, it));
        Declare(game, other);
        Assert.False(Offered(game, it));
        Turn(game, P0);
        Pay(game, it, "{T}");
        Assert.Equal("Graveyard,Graveyard,Battlefield,Battlefield", Zones(game, foe, mine, other, it));
    }

    [Theory]
    [InlineData("Ghoul Ox Ox Ox", true)]
    [InlineData("Ghoul Ox Ox Trick", false)]
    [InlineData("Ox Ghoul Ox Ox", false)]
    public void Ashen_Ghoul_rises_in_your_upkeep_from_under_three_creatures(string grave, bool rises)
    {
        var game = Start();
        Assert.True(Has(game, Play(game, "Ashen Ghoul", "{3}{B}"), "Haste"));
        ObjectId it = default;
        foreach (var name in grave.Split(' '))
            if (name == "Ghoul") it = Grave(game, "Ashen Ghoul"); else Grave(game, name == "Ox" ? Creature("Ox") : Trick());
        Assert.False(Offered(game, it, "{B}"));
        Turn(game, P1, Step.Upkeep);
        Assert.False(Offered(game, it, "{B}"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(rises, Offered(game, it, "{B}"));
        if (!rises) return;
        Pay(game, it, "{B}");
        Assert.Equal((Zone.Battlefield, 4), (In(game, it), game.P0().Graveyard.Count + 1));
    }

    [Fact]
    public void Heirloom_Epic_is_read_with_the_help_of_creatures()
    {
        var game = Start();
        var it = Play(game, "Heirloom Epic", "{1}");
        Assert.False(Offered(game, it, "{3}"));
        var all = Enumerable.Range(0, 3).Select(_ => Mine(game)).ToArray();
        Foe(game);
        Assert.False(Offered(game, it));
        OnlyAsASorcery(game, it, "{1}");
        Pool(game, "{1}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.Equal((1, "TTT", 0, true), (Hand(game), Turned(game, all), game.P0().Pool.Total, Tapped(game, it)));
    }

    [Theory]
    [InlineData("Mine|Other", 14)]
    [InlineData("Mine", 17)]
    [InlineData("None", 20)]
    public void Burn_at_the_Stake_burns_for_three_by_each_creature_tapped(string tapped, int life)
    {
        var game = Start(new Do("P1"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Tire(game, Mine(game, name: "Tired"));
        Then(game, "P1", tapped);
        var it = Play(game, "Burn at the Stake", "{2}{R}{R}{R}", settle: false);
        Assert.Equal((tapped.Contains("Mine"), tapped.Contains("Other")), (Tapped(game, mine), Tapped(game, other)));
        game.Emit(new Untapped(mine));
        Settle(game);
        Assert.Equal((life, Zone.Graveyard), (Life(game, P1), In(game, it)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Spinning_Darkness_is_cast_for_the_top_three_black_cards_of_the_graveyard(bool paid)
    {
        var game = Start(new Do("Foe|Dark"));
        var (foe, dark) = (Foe(game, 3, 3), Foe(game, name: "Dark", cost: "{B}"));
        Grave(game, Trick("{B}", name: "A")); Grave(game, Trick("{B}", name: "B")); Grave(game, Trick("{G}", name: "Green"));
        var it = Held(game, "Spinning Darkness");
        Assert.False(For(game, it, ""));
        Grave(game, Trick("{B}", name: "C")); Grave(game, Trick("{B}", name: "D"));
        if (paid) Play(game, "Spinning Darkness", "{4}{B}{B}");
        else As(game, it, "");
        Assert.Equal((Zone.Graveyard, Zone.Battlefield, 23), (In(game, foe), In(game, dark), Life(game)));
        Assert.Equal((paid ? "" : "B,C,D", paid ? "A,B,C,D,Green,Spinning Darkness" : "A,Green,Spinning Darkness"), (ExileOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Kaya_sees_through_hexproof(bool here)
    {
        var game = Start(new Do("Foe|P1"), new Do("P0"));
        ObjectId kaya = default;
        if (here) { kaya = As(game, "Kaya, Bane of the Dead", "{3}{W}{B}{B}"); Assert.Equal(7, Counters(game, kaya, "loyalty")); }
        var foe = Foe(game, keywords: "Hexproof"); Put(game, "Leyline of Sanctity", P1);
        Assert.Equal((here, here), (For(game, Held(game, "Duress"), "{B}"), For(game, Held(game, "Doom Blade"), "{1}{B}")));
        if (!here) return;
        game.Take(Abilities(game, kaya).Single(), P0);
        Settle(game);
        Assert.Equal((Zone.Exile, 4), (In(game, foe), Counters(game, kaya, "loyalty")));
        As(game, "Lava Spike", "{R}");
        Assert.Equal(17, Life(game, P1));
        Mine(game, keywords: "Hexproof");
        Turn(game, P1);
        Assert.False(For(game, Held(game, "Doom Blade", P1), "{1}{B}", by: P1));
    }

    [Theory]
    [InlineData("theirs", true, "A,B", "")]
    [InlineData("theirs", false, "", "A,B")]
    [InlineData("yours", true, "", "A,B,Mind Rot")]
    public void Nephalia_Academy_saves_what_an_opponent_makes_you_discard(string whose, bool yes, string top, string grave)
    {
        var game = Start(new Do("P0", yes: yes), new Do("P0"));
        var it = PlayLand(game, "Nephalia Academy");
        Assert.Equal("C", TapsFor(game, it));
        Junk(game, name: "A"); Junk(game, name: "B");
        if (whose == "theirs") { Turn(game, P1); As(game, "Mind Rot", "{2}{B}", by: P1); }
        else As(game, "Mind Rot", "{2}{B}");
        Assert.Equal((grave, 0, "0-2"), (GraveOf(game), Hand(game), Flow(game)));
        Assert.Equal(top, string.Join(",", TopOf(game, 2).Split(',').Where(x => x != "Forest").Order()));
    }

    [Theory]
    [InlineData("theirs", Zone.Battlefield)]
    [InlineData("yours", Zone.Graveyard)]
    public void Dodecapod_lands_on_its_feet_when_an_opponent_has_it_discarded(string whose, Zone zone)
    {
        var game = Start(new Do("P0"), new Do("P0"));
        Assert.Equal("3/3", PT(game, Play(game, "Dodecapod", "{4}")));
        var it = Held(game, "Dodecapod"); Junk(game);
        if (whose == "theirs") { Turn(game, P1); As(game, "Mind Rot", "{2}{B}", by: P1); }
        else As(game, "Mind Rot", "{2}{B}");
        Assert.Equal((zone, "0-2"), (In(game, it), Flow(game)));
        if (whose == "theirs") Assert.Equal(("5/5", 2, P0), (PT(game, it), Counters(game, it), Whose(game, it)));
    }

    [Fact]
    public void Tangle_Kelp_holds_a_creature_that_attacked_last_turn()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Tangle Kelp", "{U}");
        Assert.True(Tapped(game, foe));
        Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
        Fight(game, [foe]);
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Fall_from_Favor_crowns_you_and_holds_a_creature_of_any_but_the_monarch()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        Play(game, "Fall from Favor", "{2}{U}");
        Assert.Equal((true, P0), (Tapped(game, foe), game.State.Monarch));
        Turn(game, P1, Step.Untap);
        Assert.True(Tapped(game, foe));
        Fight(game, [Foe(game, name: "Other")]);
        Assert.Equal(P1, game.State.Monarch);
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.False(Tapped(game, foe));
    }

    [Fact]
    public void Hawkeye_adds_his_power_to_noncombat_damage_done_to_them()
    {
        var game = Start();
        var it = Play(game, "Hawkeye, Young Avenger", "{3}{R}");
        Assert.Equal("2/4 Reach", Is(game, it));
        var (mine, own, foe) = (Mine(game, 1, 9), Mine(game, 1, 9, "Own"), Foe(game, 1, 20));
        Count(game, it, "+1/+1", 1);
        Hit(game, mine, P1, 1, false);
        Assert.Equal(16, Life(game, P1));
        Hit(game, mine, P1, 1);
        Hit(game, mine, foe, 1); Hit(game, mine, own, 1); Hit(game, foe, P0, 1, false); Hit(game, foe, mine, 1);
        Assert.Equal((15, 4, 1, 19, 1), (Life(game, P1), Damage(game, foe), Damage(game, own), Life(game), Damage(game, mine)));
    }

    [Theory]
    [InlineData(3, false, "Foe")]
    [InlineData(4, false, "Foe,Other")]
    [InlineData(1, false, "")]
    [InlineData(3, true, "Foe")]
    [InlineData(1, true, "")]
    public void Sphere_of_Safety_taxes_attackers_by_your_enchantments(int lands, bool walker, string attacked)
    {
        var game = Start();
        Play(game, "Sphere of Safety", "{4}{W}"); Charm(game); Charm(game, P1); Mine(game);
        var planeswalker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 9 }, P0);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        Settle(game); Turn(game, P1);
        if (walker) foreach (var x in new[] { foe, other }) Of(game, P1).Aims[x] = TargetRef.Of(planeswalker);
        Assert.Equal(attacked, Declare(game, foe, other));
        Assert.Equal(attacked == "" ? lands : lands - 2 * attacked.Split(',').Length, game.State.Battlefield.Count(x => x.Card.Name == "Plains" && !x.Tapped));
    }

    [Fact]
    public void Ghalta_costs_less_by_the_power_of_your_creatures()
    {
        var game = Start();
        Mine(game, 7, 1); Foe(game, 9, 9);
        var it = Play(game, "Ghalta, Primal Hunger", "{3}{G}{G}");
        Assert.Equal("12/12 Trample", Is(game, it));
        game.MoveToZone(it, Zone.Exile);
        Mine(game, 9, 1);
        Play(game, "Ghalta, Primal Hunger", "{G}{G}");
    }

    [Theory]
    [InlineData("Forest", "B")]
    [InlineData("Ancient Tomb", "B")]
    [InlineData("Sol Ring", "CC")]
    [InlineData("City of Brass", "B")]
    public void Contamination_turns_what_lands_make_into_one_black_mana(string source, string made)
    {
        var game = Start();
        Play(game, "Contamination", "{2}{B}");
        Assert.Equal(made, Makes(game, Put(game, source)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Contamination_feeds_on_a_creature_each_upkeep(bool fed)
    {
        var game = Start();
        var it = Play(game, "Contamination", "{2}{B}");
        if (fed) Mine(game);
        Foe(game); Stone(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((fed ? Zone.Battlefield : Zone.Graveyard, fed ? "Mine" : "Contamination"), (In(game, it), GraveOf(game)));
    }

    [Theory]
    [InlineData("Stone|Rock", "4/4")]
    [InlineData("Rock", "3/3")]
    [InlineData("None", "2/2")]
    public void Arsenal_Thresher_is_armed_by_the_artifacts_revealed(string revealed, string size)
    {
        var game = Start(new Do(few: true));
        Held(game, Thing("Stone", "{2}", "Artifact")); Held(game, Thing("Rock", "{2}", "Artifact")); Held(game, Thing("Charm", "{2}", "Enchantment"));
        Say(game, "", revealed);
        var it = As(game, "Arsenal Thresher", "{2}{W}{U}");
        Assert.Equal((size, 3), (PT(game, it), Hand(game)));
        Assert.Equal("Rock,Stone", Offer(game));
        Assert.Equal(revealed == "None" ? "" : string.Join(",", revealed.Split('|').Order()), string.Join(",", game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Select(x => game.State.Object(x).Card.Name).Where(x => x != "Arsenal Thresher").Order()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Malleable_Impostor_is_a_flying_faerie_of_what_it_copies(bool copies)
    {
        var game = Start(new Do("Foe|Mine", yes: copies));
        Mine(game); Foe(game, 3, 4, keywords: "Trample"); Foe(game, name: "Rival");
        Turn(game, P1);
        Assert.True(Has(game, Held(game, "Malleable Impostor"), "Flying"));
        var it = Play(game, "Malleable Impostor", "{3}{U}");
        Assert.Equal(copies ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (!copies) return;
        Assert.Equal(("3/4 Green Creature Bear Faerie Shapeshifter", "3/4 Flying,Trample"), (Looks(game, it), Is(game, it)));
        Assert.Equal("Foe,Rival", Offer(game));
    }

    [Theory]
    [InlineData("died", true)]
    [InlineData("discarded", false)]
    [InlineData("earlier", false)]
    public void Activated_Sleeper_is_a_creature_that_died_this_turn(string how, bool copies)
    {
        var game = Start();
        if (how == "earlier") { Dies(game, Foe(game, 4, 5)); Turn(game, P1); Turn(game, P0); }
        if (how == "died") Dies(game, Foe(game, 4, 5));
        if (how == "discarded") Grave(game, Creature("Foe", 4, 5), P1);
        game.Emit(new StepBegan(Step.End, P0));
        var it = Play(game, "Activated Sleeper", "{2}{B}");
        Assert.Equal(copies ? Zone.Battlefield : Zone.Graveyard, In(game, it));
        if (copies) Assert.Equal(("4/5 Green Creature Bear Phyrexian", false), (Looks(game, it), Has(game, it, "Flash")));
    }

    [Fact]
    public void Imposter_Mech_is_a_vehicle_of_what_it_copies()
    {
        var game = Start(new Do("Foe"));
        Foe(game, 4, 5, keywords: "Flying"); var crew = Mine(game, 3, 3);
        var it = Play(game, "Imposter Mech", "{1}{U}");
        Assert.Equal(("Green Artifact Vehicle", "Flying"), (Looks(game, it), Is(game, it).Split(' ')[1]));
        Pay(game, it, text: "crew");
        Assert.Equal((true, "4/5 Flying"), (Tapped(game, crew), Is(game, it)));
        Assert.Contains("Creature", Now(game, it).Types);
    }

    [Fact]
    public void Imposter_Mech_that_copies_nothing_is_crewed_by_three()
    {
        var game = Start(new Do(yes: false));
        Foe(game);
        var it = Play(game, "Imposter Mech", "{1}{U}");
        Mine(game);
        Assert.False(Offered(game, it));
        var other = Mine(game, 1, 1);
        Pay(game, it, text: "crew");
        Assert.Equal(("3/1 Blue Artifact Creature Vehicle", true), (Looks(game, it), Tapped(game, other)));
    }

    [Theory]
    [InlineData(2, true, "4/4")]
    [InlineData(0, true, "2/2")]
    public void Altered_Ego_outgrows_what_it_copies_and_cant_be_countered(int x, bool mine, string size)
    {
        var game = Start(new Do(mine ? "Mine" : "Foe"), new Do("Altered Ego"));
        Mine(game); Foe(game, 9, 9);
        Say(game, "Choose X", x.ToString());
        var it = As(game, "Altered Ego", $"{{{2 + x}}}{{G}}{{U}}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal((Zone.Battlefield, size, x, "Mine"), (In(game, it), PT(game, it), Counters(game, it), game.State.Object(it).Card.Name));
    }

    [Theory]
    [InlineData("artifact", "Stone")]
    [InlineData("enchantment", "Charm")]
    [InlineData("draw", "")]
    public void Insidious_Fungus_rots_something_or_draws_and_drops_a_land(string mode, string gone)
    {
        var game = Start(new Do("Stone|Charm|Island", says: mode));
        var it = Play(game, "Insidious Fungus", "{G}");
        Stone(game, P1); Charm(game, P1);
        var island = Held(game, "Island"); Held(game, Bear);
        game.Take(game.LegalActions(P0) is var _ && Offered(game, it, "{2}") ? Abilities(game, it).First(x => x.Text.Contains(mode, StringComparison.OrdinalIgnoreCase) || x.Text.Contains("choose one", StringComparison.OrdinalIgnoreCase)) : null, P0);
        Settle(game);
        Assert.Equal((Zone.Graveyard, gone), (In(game, it), GraveOf(game, P1)));
        if (mode == "draw") Assert.Equal((Zone.Battlefield, true, 2), (In(game, island), Tapped(game, island), Hand(game)));
        else Assert.Equal((Zone.Hand, 2), (In(game, island), Hand(game)));
    }

    [Fact]
    public void Into_the_Pit_casts_from_the_library_for_a_nonland_permanent()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Into the Pit", "{2}{B}");
        var (spell, body) = (Top(game, Trick("{2}", name: "Spell")), Mine(game));
        Tire(game, Put(game, "Swamp"));
        Assert.False(For(game, spell, "{1}"));
        As(game, spell, "{2}");
        Assert.Equal((Zone.Graveyard, Zone.Graveyard, Zone.Battlefield), (In(game, spell), In(game, body), In(game, it)));
        var land = Top(game, "Island");
        Settle(game);
        Assert.Equal((true, false, false), (game.State.Object(land).IsKnownTo(P0), game.State.Object(land).IsKnownTo(P1), game.State.Object(game.P0().Library[1]).IsKnownTo(P0)));
        Assert.False(CanCast(game, land));
        var last = Top(game, Trick("{2}", name: "Last"));
        game.MoveToZone(it, Zone.Hand);
        Assert.False(For(game, last, "{2}"));
    }

    [Fact]
    public void Predatory_Impetus_goads_its_creature_which_must_be_blocked()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        Play(game, "Predatory Impetus", "{4}{G}");
        Assert.Equal("5/5", PT(game, foe));
        Turn(game, P1);
        Assert.Equal("Foe", AttacksUnbidden(game));
        Assert.Equal("Mine", Blocks(game));
        Strike(game);
        Assert.Equal(Zone.Graveyard, In(game, mine));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Qarsi_Revenant_renews_a_creature_with_three_keyword_counters(string target)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Qarsi Revenant", "{1}{B}{B}");
        Assert.Equal("3/3 Deathtouch,Flying,Lifelink", Is(game, it));
        var body = target == "Foe" ? Foe(game) : Mine(game);
        Assert.False(Offered(game, it, "{2}{B}"));
        Dies(game, it);
        OnlyAsASorcery(game, it, "{2}{B}");
        Pay(game, it, "{2}{B}");
        Assert.Equal((Zone.Exile, "2/2 Deathtouch,Flying,Lifelink"), (In(game, it), Is(game, body)));
        Assert.Equal((1, 1, 1), (Counters(game, body, "flying"), Counters(game, body, "deathtouch"), Counters(game, body, "lifelink")));
    }

    [Theory]
    [InlineData("P0|P1", 1, 0, 1)]
    [InlineData("P1|P0", 0, 1, 0)]
    public void Cybernetica_Datasmith_serves_one_player_a_card_and_the_other_a_robot(string order, int mine, int theirs, int robots)
    {
        var game = Start(new Do(order));
        var it = Play(game, "Cybernetica Datasmith", "{1}{U}{B}");
        Pay(game, it, "{U}{T}");
        Assert.Equal((mine, theirs, robots), (Hand(game), Hand(game, P1), Tokens(game, P1).Count));
        var robot = Tokens(game, robots == 1 ? P1 : P0).Single();
        Assert.Equal("4/4 Colorless Artifact Creature Robot", Looks(game, robot.Id));
        if (robots == 0) return;
        var mate = Mine(game);
        Assert.Equal("Mine", Declare(game, mate));
        Assert.Equal("", Blocks(game, (robot.Id, mate)));
        Strike(game);
        Hit(game, robot.Id, it, 4);
        Assert.Equal((Zone.Battlefield, 0), (In(game, it), Damage(game, it)));
    }

    [Theory]
    [InlineData("P0")]
    [InlineData("P1")]
    public void Varragoth_boasts_a_tutor_after_attacking(string target)
    {
        var game = Start(new Do(target + "|Wish"), new Do("Wish"));
        var it = Play(game, "Varragoth, Bloodsky Sire", "{2}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        var whose = target == "P0" ? P0 : P1;
        Deck(game, "Ox:1 Wish:9:Sorcery Ox:1", whose);
        Assert.False(Offered(game, it, "{1}{B}"));
        Fight(game, [it]);
        var (shuffles, cards) = (Shuffles(game, whose), Library(game, whose));
        Pay(game, it, "{1}{B}");
        Assert.Equal(("Wish", shuffles + 1, cards), (TopOf(game, 1, whose), Shuffles(game, whose), Library(game, whose)));
        Assert.False(Offered(game, it, "{1}{B}"));
        Turn(game, P0);
        Assert.False(Offered(game, it, "{1}{B}"));
    }

    [Theory]
    [InlineData("Creature", 1)]
    [InlineData("Artifact", 0)]
    public void Biophagus_mana_strengthens_a_creature(string type, int counters)
    {
        var game = Start(new Do(says: "Blue"));
        var it = Play(game, "Biophagus", "{1}{G}");
        var thing = Held(game, Thing("Thing", "{U}", type));
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<CastSpell>().Single(x => x.Card == thing), P0);
        Settle(game);
        Assert.Equal((Zone.Battlefield, counters, true), (In(game, thing), Counters(game, thing), Tapped(game, it)));
        Assert.Equal(0, Counters(game, As(game, Creature("Plain"), "{1}{G}")));
    }

    [Theory]
    [InlineData(2, "{2}", true, true, true)]
    [InlineData(3, "{2}", true, true, true)]
    [InlineData(1, "{2}", true, true, false)]
    [InlineData(2, "{2}", false, true, false)]
    [InlineData(2, "{2}", true, false, false)]
    public void Abaddon_gives_spells_from_your_hand_cascade_by_the_life_lost(int lost, string cost, bool yourTurn, bool fromHand, bool cascades)
    {
        var game = Start();
        var it = Play(game, "Abaddon the Despoiler", "{2}{U}{B}{R}");
        Assert.Equal("5/5 Trample", Is(game, it));
        if (!yourTurn) Turn(game, P1);
        var ox = Deck(game, "Island Ox:1")[1];
        game.ChangeLife(P1, -1, "test"); game.ChangeLife(P1, 5, "test"); game.ChangeLife(P1, 1 - lost, "test"); game.ChangeLife(P0, -5, "test");
        var spell = fromHand ? Held(game, Trick(cost, "Instant")) : Grave(game, Named("Think Twice"));
        if (!fromHand) game.ChangeLife(P1, -5, "test");
        As(game, spell, fromHand ? cost : "{2}{U}");
        Assert.Equal(cascades, In(game, ox) == Zone.Battlefield);
    }

    [Theory]
    [InlineData("theirs", "3/3 Green Creature Tyranid Warrior")]
    [InlineData("mine", "")]
    [InlineData("earlier", "")]
    public void Lictor_follows_a_creature_that_entered_for_an_opponent(string who, string made)
    {
        var game = Start();
        if (who != "mine") Come(game, Creature("Foe"), P1); else As(game, Creature("Own"), "{1}{G}");
        if (who == "earlier") Turn(game, P0);
        var it = Play(game, "Lictor", "{3}{G}");
        Assert.Equal((made, "3/3 Flash"), (Made(game), Is(game, it)));
        if (made != "") Assert.True(Has(game, Tokens(game).Single().Id, "Trample"));
    }

    [Theory]
    [InlineData("grave", true, 17, Zone.Battlefield)]
    [InlineData("hand", true, 17, Zone.Battlefield)]
    [InlineData("grave", false, 20, Zone.Graveyard)]
    public void Anrakyr_casts_an_artifact_for_life_as_he_attacks(string from, bool yes, int life, Zone zone)
    {
        var game = Start(new Do("Stone", yes: yes, few: !yes));
        var it = Play(game, "Anrakyr the Traveller", "{4}{B}");
        var stone = from == "hand" ? Held(game, Thing("Stone", "{3}", "Artifact")) : Grave(game, Thing("Stone", "{3}", "Artifact"));
        Held(game, Creature("Ox"));
        if (!yes) Say(game, "", "no");
        Declare(game, it);
        Assert.Equal((life, zone), (Life(game), In(game, stone)));
        Assert.Equal(1, Hand(game));
    }

    [Fact]
    public void Trygon_Prime_slips_another_attacker_past_the_blockers()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Trygon Prime", "{2}{G}{U}");
        var (mine, home, a, b) = (Mine(game), Mine(game, name: "Home"), Foe(game, name: "A"), Foe(game, name: "B"));
        Declare(game, it, mine);
        Assert.Equal((1, 1, 0), (Counters(game, it), Counters(game, mine), Counters(game, home)));
        Assert.Equal("B", Blocks(game, (a, mine), (b, it)));
    }

    [Fact]
    public void Trygon_Prime_alone_strengthens_itself()
    {
        var game = Start();
        var it = Put(game, "Trygon Prime");
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal((1, "Foe"), (Counters(game, it), Blocks(game, (foe, it))));
    }

    [Theory]
    [InlineData(14, true, "14:20", 6)]
    [InlineData(25, true, "25:20", 0)]
    [InlineData(14, false, "20:14", 0)]
    public void Mister_Negative_trades_life_and_draws_what_he_lost(int theirs, bool yes, string lives, int drawn)
    {
        var game = Start(new Do("P1", yes: yes, few: !yes));
        game.ChangeLife(P1, theirs - 20, "test");
        var it = Play(game, "Mister Negative", "{5}{W}{B}");
        Assert.Equal((lives, drawn, "5/5 Lifelink,Vigilance"), (Lives(game), Hand(game), Is(game, it)));
    }

    [Theory]
    [InlineData("W", 1, 20)]
    [InlineData("L", 0, 17)]
    public void Mutalith_Vortex_Beast_flips_for_a_card_or_damage(string coin, int drawn, int life)
    {
        var game = Start();
        Toss(game, coin);
        var it = Play(game, "Mutalith Vortex Beast", "{4}{U}{R}");
        Assert.Equal((drawn, life, 1, "6/6 Trample"), (Hand(game), Life(game, P1), Flips(game), Is(game, it)));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("None", false)]
    public void Dragon_Turtle_drags_itself_and_a_creature_down(string target, bool both)
    {
        var game = Start(new Do(target, few: true));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        if (!both) Say(game, "", "None");
        var it = Play(game, "Dragon Turtle", "{1}{U}{U}");
        Tire(game, other);
        Assert.Equal((true, both), (Tapped(game, it), Tapped(game, foe)));
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.Equal((true, both, false), (Tapped(game, it), Tapped(game, foe), Tapped(game, other)));
        Turn(game, P0, Step.Untap); Turn(game, P1, Step.Untap);
        Assert.Equal((false, false), (Tapped(game, it), Tapped(game, foe)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Sister_Repentia_comes_as_a_miracle_and_leaves_a_blessing(bool first)
    {
        var game = Start();
        if (!first) Draws(game, 1);
        var it = Top(game, "Sister Repentia");
        Pool(game, "{W}{B}");
        Draws(game, 1);
        Assert.Equal(first ? Zone.Battlefield : Zone.Hand, In(game, it));
        if (!first) it = Play(game, "Sister Repentia", "{3}{W}{B}");
        var cards = Hand(game);
        Dies(game, it);
        Assert.Equal((22, cards + 2), (Life(game), Hand(game)));
    }

    [Theory]
    [InlineData("P1", 2)]
    [InlineData("P0", 1)]
    public void Malanthrope_grows_by_the_creature_cards_it_exiles(string target, int counters)
    {
        var game = Start(new Do(target));
        foreach (var card in new[] { Creature("A"), Golem("B"), Trick(name: "C") }) Grave(game, card, P1);
        Grave(game, Creature("D"));
        var it = Play(game, "Malanthrope", "{1}{G}{U}");
        Assert.Equal((counters, true), (Counters(game, it), Has(game, it, "Flying")));
        Assert.Equal((target == "P1" ? "" : "D", target == "P1" ? "A,B,C" : ""), (ExileOf(game), ExileOf(game, P1)));
    }

    [Fact]
    public void Sun_Warriors_bend_a_red_mana_for_each_creature_you_control()
    {
        var game = Start();
        var it = Play(game, "Sun Warriors", "{2}{R}{W}");
        Mine(game); Foe(game);
        Pay(game, it, "{5}");
        Assert.Equal("1/1 White Creature Ally", Made(game));
        Declare(game, it);
        Assert.Equal("RRR", Pooled(game));
        Blocks(game); Go(game, Step.CombatDamage);
        Assert.Equal("RRR", Pooled(game));
        Go(game, Step.EndCombat); game.Emit(new CombatEnded()); Go(game, Step.Main2);
        Assert.Equal("", Pooled(game));
    }

    [Fact]
    public void Braid_of_Fire_adds_a_red_mana_for_each_age_counter()
    {
        var game = Start();
        var it = Play(game, "Braid of Fire", "{1}{R}");
        int Made() => game.Log.OfType<ManaAdded>().Where(x => x.Player == P0 && x.Color == Color.Red).Sum(x => x.Amount);
        foreach (var age in new[] { 1, 2, 3 })
        {
            var before = Made();
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((age, age, Zone.Battlefield), (Counters(game, it, "age"), Made() - before, In(game, it)));
        }
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, Counters(game, it, "age"));
    }

    [Fact]
    public void Braid_of_Fire_declined_goes_out()
    {
        var game = Start(new Do(yes: false));
        var it = Put(game, "Braid of Fire");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Open_Communications_beams_a_creature_up_from_the_graveyard()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Open Communications", "{U}");
        Assert.Equal((1, Zone.Graveyard), (Hand(game), In(game, it)));
        Foe(game);
        Assert.False(For(game, it, "{2}{U}"));
        var mine = Mine(game);
        Assert.False(For(game, it, "{1}{U}"));
        As(game, it, "{2}{U}", settle: false);
        Assert.Equal(Zone.Hand, In(game, mine));
        Settle(game);
        Assert.Equal((3, Zone.Exile), (Hand(game), In(game, it)));
    }

    [Theory]
    [InlineData("{W}{U}{B}{2}{1}", 3)]
    [InlineData("{6}", 0)]
    public void Arcbound_Wanderer_enters_with_sunburst_and_passes_its_counters_on(string mana, int counters)
    {
        var game = Start(new Do("Golem"));
        Mine(game); var golem = Put(game, Golem(), P0);
        var it = As(game, "Arcbound Wanderer", mana);
        if (counters == 0) { Assert.Equal((Zone.Graveyard, 0), (In(game, it), Counters(game, golem))); return; }
        Assert.Equal((counters, "3/3"), (Counters(game, it), PT(game, it)));
        Count(game, it, "+1/+1", 1);
        Dies(game, it);
        Assert.Equal(4, Counters(game, golem));
    }

    [Theory]
    [InlineData("{3}{R}{R/W}", 18)]
    [InlineData("{1}{G}", 20)]
    public void Fiery_Bombardment_burns_by_the_red_symbols_of_the_creature(string cost, int life)
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Fiery Bombardment", "{1}{R}");
        Assert.False(Offered(game, it, "{2}"));
        var mine = Mine(game, cost: cost);
        Pay(game, it, "{2}");
        Assert.Equal((Zone.Graveyard, life), (In(game, mine), Life(game, P1)));
    }

    /// <summary>Puts as many cards that do nothing into your graveyard.</summary>
    static void Bury(Game game, int count)
    {
        for (var i = 0; i < count; i++) Grave(game, Trick(name: $"Dust{i}"));
    }

    [Fact]
    public void Geist_of_the_Lonely_Vigil_attacks_with_delirium()
    {
        var game = Start();
        var it = Play(game, "Geist of the Lonely Vigil", "{1}{W}");
        Assert.Equal("2/3 Defender,Flying", Is(game, it));
        Grave(game, Golem()); Grave(game, Trick());
        foreach (var x in new[] { "Land", "Instant", "Enchantment" }) Grave(game, Trick("{1}", x), P1);
        Assert.Equal("", Declare(game, it));
        Grave(game, Trick("{1}", "Instant"));
        Assert.Equal("Geist of the Lonely Vigil", Declare(game, it));
    }

    [Fact]
    public void Slithering_Shade_attacks_hellbent()
    {
        var game = Start();
        var it = Play(game, "Slithering Shade", "{B}");
        Pay(game, it, "{B}"); Pay(game, it, "{B}");
        Assert.Equal("2/3 Defender", Is(game, it));
        var junk = Junk(game);
        Assert.Equal("", Declare(game, it));
        game.MoveToZone(junk, Zone.Graveyard); Junk(game, P1);
        Assert.Equal("Slithering Shade", Declare(game, it));
    }

    [Theory]
    [InlineData(4, "Foe,Other")]
    [InlineData(3, "Foe")]
    [InlineData(1, "")]
    public void Collective_Restraint_taxes_attackers_by_your_domain(int lands, string attacked)
    {
        var game = Start();
        Play(game, "Collective Restraint", "{3}{U}");
        foreach (var land in new[] { "Forest", "Forest", "Island" }) Put(game, land);
        for (var i = 0; i < lands; i++) Put(game, "Plains", P1);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Turn(game, P1);
        Assert.Equal(attacked, Declare(game, foe, other));
    }

    [Theory]
    [InlineData("Unholy Heat", "{R}", "Foe", false, 2)]
    [InlineData("Unholy Heat", "{R}", "Foe", true, 6)]
    [InlineData("Unholy Heat", "{R}", "Walker", true, 6)]
    public void Unholy_Heat_burns_hotter_with_delirium(string name, string mana, string target, bool delirium, int damage)
    {
        var game = Start(new Do(target));
        var foe = Foe(game, 1, 9); var walker = Put(game, Thing("Walker", "{3}", "Planeswalker") with { Loyalty = 9 }, P1);
        Settle(game);
        Grave(game, Golem()); Grave(game, Trick());
        if (delirium) Grave(game, Trick("{1}", "Enchantment"));
        Play(game, name, mana);
        Assert.Equal(target == "Foe" ? (damage, 9) : (0, 9 - damage), (Damage(game, foe), Counters(game, walker, "loyalty")));
        Assert.Equal("Foe,Walker", Offer(game));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void Whispers_of_Emrakul_take_two_cards_with_delirium(bool delirium, int left)
    {
        var game = Start();
        for (var i = 0; i < 3; i++) Junk(game, P1);
        Grave(game, Golem()); Grave(game, Trick());
        if (delirium) Grave(game, Trick("{1}", "Instant"));
        Play(game, "Whispers of Emrakul", "{1}{B}");
        Assert.Equal((left, 0), (Hand(game, P1), Of(game, P1).Asked.OfType<ChooseTargets>().Count()));
    }

    [Theory]
    [InlineData(3, "7/7")]
    [InlineData(4, "2/2")]
    public void Join_the_Dead_digs_deeper_with_four_permanent_cards(int cards, string size)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 12, 12);
        Bury(game, 3); Grave(game, "Island");
        for (var i = 1; i < cards; i++) Grave(game, Bear);
        Play(game, "Join the Dead", "{1}{B}{B}");
        Assert.Equal(size, PT(game, foe));
        Turn(game, P1);
        Assert.Equal("12/12", PT(game, foe));
    }

    [Theory]
    [InlineData("Instant", 3)]
    [InlineData("Artifact", 2)]
    public void Fiery_Impulse_burns_for_three_with_spell_mastery(string second, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Grave(game, Trick()); Grave(game, Trick("{1}", second)); Grave(game, Trick("{1}", "Instant"), P1);
        Play(game, "Fiery Impulse", "{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData(5, Zone.Hand)]
    [InlineData(6, Zone.Battlefield)]
    public void Stitch_Together_returns_a_creature_to_the_battlefield_at_threshold(int others, Zone zone)
    {
        var game = Start(new Do("Ogre"));
        var ogre = Grave(game, Creature("Ogre"));
        Bury(game, others);
        Play(game, "Stitch Together", "{B}{B}");
        Assert.Equal(zone, In(game, ogre));
    }

    [Theory]
    [InlineData(6, 20)]
    [InlineData(7, 16)]
    public void Kamahls_Sledge_also_strikes_the_controller_at_threshold(int cards, int life)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Bury(game, cards);
        Play(game, "Kamahl's Sledge", "{5}{R}{R}");
        Assert.Equal((4, 20, life), (Damage(game, foe), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(6, "Foe|P1|Other", 2, 2, 18)]
    [InlineData(7, "Foe|P1|Other", 4, 4, 16)]
    [InlineData(7, "P1", 0, 0, 16)]
    public void Shower_of_Coals_burns_up_to_three_targets(int cards, string targets, int first, int second, int life)
    {
        var game = Start(new Do(targets));
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        Bury(game, cards);
        Play(game, "Shower of Coals", "{3}{R}{R}");
        Assert.Equal((first, second, life, 20), (Damage(game, foe), Damage(game, other), Life(game, P1), Life(game)));
    }

    [Theory]
    [InlineData(false, "A,B")]
    [InlineData(true, "C,D")]
    public void Gruesome_Discovery_lets_you_choose_after_a_death(bool died, string gone)
    {
        var game = Start(new Do("P1|C|D"), new Do("A|B"));
        foreach (var name in new[] { "A", "B", "C", "D" }) Junk(game, P1, name);
        if (died) { var token = Token(game, Creature("Token"), P0); Dies(game, token); }
        Play(game, "Gruesome Discovery", "{2}{B}{B}");
        Assert.Equal(gone, GraveOf(game, P1));
        Assert.Equal(died ? 4 : 0, game.Log.OfType<Revealed>().SelectMany(x => x.Objects).Distinct().Count());
    }

    [Theory]
    [InlineData(false, 20)]
    [InlineData(true, 13)]
    public void Arrow_Storm_cant_be_prevented_after_a_raid(bool raid, int life)
    {
        var game = Start(new Do("P1"));
        var mine = Mine(game);
        if (raid) { Fight(game, [mine]); Go(game, Step.Main2); }
        Put(game, "Energy Field", P1);
        Play(game, "Arrow Storm", "{3}{R}{R}");
        Assert.Equal(life, Life(game, P1));
    }

    [Fact]
    public void Arrow_Storm_deals_four_without_a_raid()
    {
        var game = Start(new Do("P1"));
        Play(game, "Arrow Storm", "{3}{R}{R}");
        Assert.Equal(16, Life(game, P1));
    }

    [Theory]
    [InlineData(2, "1/3", Zone.Battlefield)]
    [InlineData(5, "", Zone.Exile)]
    [InlineData(0, "3/5", Zone.Battlefield)]
    public void Necrotic_Wound_shrinks_by_your_dead_creatures_and_exiles(int dead, string size, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 5);
        for (var i = 0; i < dead; i++) Grave(game, Bear);
        Grave(game, Trick()); Grave(game, Bear, P1);
        Play(game, "Necrotic Wound", "{B}");
        Assert.Equal(zone, In(game, foe));
        if (size == "") return;
        Assert.Equal(size, PT(game, foe));
        game.Destroy(foe); Settle(game);
        Assert.Equal(Zone.Exile, In(game, foe));
    }

    [Theory]
    [InlineData("{W}{U}{B}{3}", 3)]
    [InlineData("{6}", 0)]
    [InlineData("{W}{U}{B}{R}{G}{G}", 5)]
    public void Together_as_One_converges(string mana, int x)
    {
        var game = Start();
        Then(game, "P0", "P1");
        As(game, "Together as One", mana);
        Assert.Equal((x, 20 + x, 20 - x), (Hand(game), Life(game), Life(game, P1)));
    }

    [Theory]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Proft_waits_for_threshold_or_is_discarded(int cards, bool castable)
    {
        var game = Start(new Do("Foe"));
        Bury(game, cards);
        var it = Held(game, "Proft, Sinister Mastermind");
        Assert.Equal(castable, For(game, it, "{2}{B}"));
        if (castable) { Assert.Equal("5/5 Menace", Is(game, Play(game, "Proft, Sinister Mastermind", "{2}{B}"))); return; }
        var foe = Foe(game, 4, 4);
        Pay(game, it, "{B}");
        Assert.Equal((Zone.Graveyard, "1/3"), (In(game, it), PT(game, foe)));
    }

    [Theory]
    [InlineData(6, 0, 6)]
    [InlineData(7, 1, 9)]
    public void Cephalid_Sage_draws_at_threshold(int cards, int hand, int buried)
    {
        var game = Start();
        Bury(game, cards);
        Assert.Equal("2/3", PT(game, Play(game, "Cephalid Sage", "{3}{U}")));
        Assert.Equal((hand, buried), (Hand(game), game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(6, "")]
    [InlineData(7, "Foe,Other")]
    public void Setons_Desire_draws_every_blocker_at_threshold(int cards, string blocking)
    {
        var game = Start(new Do("Mine"), new Do());
        var mine = Mine(game); var second = Mine(game, name: "Second");
        Foe(game); Foe(game, name: "Other"); Tire(game, Foe(game, name: "Tired"));
        Play(game, "Seton's Desire", "{2}{G}");
        Assert.Equal("4/4", PT(game, mine));
        Bury(game, cards);
        Declare(game, mine, second);
        Assert.Equal(blocking, Blocks(game));
        Assert.All(game.State.Battlefield.Where(x => x.Blocking is not null), x => Assert.Equal(mine, x.Blocking));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    public void Masked_Gorgon_shields_green_and_white_from_gorgons_and_at_threshold_itself_from_them(int cards)
    {
        var game = Start();
        var it = Play(game, "Masked Gorgon", "{4}{B}");
        Bury(game, cards);
        var (green, white, red, gorgon) = (Foe(game, 1, 9), Foe(game, 1, 9, "White", cost: "{W}"), Foe(game, 1, 9, "Red", cost: "{R}"), Foe(game, 1, 1, "Kin", "Gorgon", "{B}"));
        foreach (var x in new[] { green, white, red }) { Hit(game, gorgon, x, 2); Hit(game, x, it, 1); }
        Assert.Equal((0, 0, 2), (Damage(game, green), Damage(game, white), Damage(game, red)));
        Assert.Equal(cards == 7 ? 1 : 3, Damage(game, it));
        Hit(game, red, green, 1);
        Assert.Equal(1, Damage(game, green));
    }

    [Theory]
    [InlineData("enchantment", true)]
    [InlineData("room", true)]
    [InlineData("theirs", false)]
    [InlineData("artifact", false)]
    public void Stalked_Researcher_attacks_after_something_eerie(string what, bool attacks)
    {
        var game = Start();
        var it = Play(game, "Stalked Researcher", "{1}{U}");
        Assert.Equal("3/3 Defender", Is(game, it));
        if (what == "room")
        {
            Play(game, "Derelict Attic // Widow's Walk", "{2}{B}");
            Turn(game, P0);
            Assert.Equal("", Declare(game, it));
            Turn(game, P0);
            Pool(game, "{3}{B}");
            game.Emit(new PriorityGiven(P0));
            game.Take(game.LegalActions(P0).First(x => x is UnlockDoor), P0);
            Settle(game);
        }
        else if (what == "theirs") Come(game, Thing("Charm", "{1}", "Enchantment"), P1);
        else Come(game, Thing("Thing", "{1}", what == "artifact" ? "Artifact" : "Enchantment"));
        Assert.Equal(attacks ? "Stalked Researcher" : "", Declare(game, it));
        Turn(game, P0);
        Assert.Equal("", Declare(game, it));
    }
}
