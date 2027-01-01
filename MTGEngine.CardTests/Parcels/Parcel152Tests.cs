using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 152: cards of one short line that no other card has.</summary>
public sealed class Parcel152Tests : CardPlay
{
    /// <summary>Answers as its <see cref="Do"/> does, but where a prompt has a part of <see cref="Picks"/> with the names there ("" for none, "yes", "no", a number); keeps what was asked.</summary>
    sealed class Mind(Do rest) : IDecisionMaker
    {
        public Do Rest => rest;

        public readonly List<Decision> Asked = [];

        public readonly Dictionary<string, string> Picks = [];

        public Func<GameState, Decision, DecisionResponse> Says;

        public DecisionResponse Decide(GameState state, Decision decision)
        {
            Asked.Add(decision);
            if (Says?.Invoke(state, decision) is { } said) return said;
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

    /// <summary>Opens a locked door of a room for exactly this mana.</summary>
    static void Unlock(Game game, ObjectId room, string mana)
    {
        bool Open(string pool)
        {
            Pool(game, pool);
            game.Emit(new PriorityGiven(P0));
            return game.LegalActions(P0).OfType<UnlockDoor>().Any(x => x.Room == room);
        }
        foreach (var less in TooLittle(mana)) Assert.False(Open(less), $"opens for {less}");
        Assert.True(Open(mana), "can't be unlocked");
        game.Take(game.LegalActions(P0).OfType<UnlockDoor>().Single(x => x.Room == room), P0);
        Assert.Equal(0, game.P0().Pool.Total);
        Settle(game);
    }

    /// <summary>The next roll of a die with so many sides shows this number.</summary>
    static void Roll(Game game, int number, int sides)
    {
        while (game.Rng.Copy().Next(1, sides + 1) != number) game.Rng.Next(1, sides + 1);
    }

    static ObjectId Walker(Game game, int loyalty = 5, PlayerId? owner = null, string name = "Walker", string subtype = "Ajani")
    {
        var id = Put(game, Thing(name, "{3}", "Planeswalker") with { Subtypes = [subtype] }, owner ?? P0);
        game.Emit(new CountersChanged(id, "loyalty", loyalty - Counters(game, id, "loyalty")));
        Settle(game);
        return id;
    }

    static TurnFaceUp Turning(Game game, ObjectId card, string mana)
    {
        Pool(game, mana);
        game.Emit(new PriorityGiven(P0));
        return game.LegalActions(P0).OfType<TurnFaceUp>().SingleOrDefault(x => x.Permanent == card);
    }

    /// <summary>Casts a spell at this target, for this mana.</summary>
    static ObjectId Shot(Game game, string spell, string mana, string at, PlayerId? by = null)
    {
        Say(game, "target", at, by);
        return As(game, spell, mana, by: by);
    }

    static bool Playable(Game game, ObjectId card, string mana = "", PlayerId? by = null)
    {
        Pool(game, mana, by);
        game.Emit(new PriorityGiven(by ?? P0));
        return game.LegalActions(by ?? P0).Any(x => x is CastSpell cast && cast.Card == card || x is PlayLand land && land.Card == card);
    }

    /// <summary>Plays the back face of a card in the hand as a land.</summary>
    static ObjectId LandBack(Game game, string card)
    {
        var id = Held(game, card);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == id && x.Back), P0);
        Settle(game);
        return id;
    }

    static ObjectId Exiled(Game game, string card, PlayerId? owner = null) => Put(game, card, owner, Zone.Exile);

    static ObjectId Exiled(Game game, CardDefinition card, PlayerId? owner = null) => Put(game, card, owner ?? P0, Zone.Exile);

    static string Names(Game game, PlayerId? of = null) => string.Join(",", Tokens(game, of).Select(x => x.Card.Name).Order());

    const int BackFace = -26;

    /// <summary>A Treasure token as the spells make it.</summary>
    static ObjectId Treasure(Game game)
    {
        As(game, "Strike It Rich", "{R}");
        return Tokens(game).Last(x => x.Card.Name == "Treasure").Id;
    }

    static bool Landed(Game game, ObjectId id) => game.State.Battlefield.Any(x => x.Id == id);

    [Theory]
    [InlineData("Zombie", true)]
    [InlineData("Bear", false)]
    public void Gravecrawler_is_cast_from_the_graveyard_beside_a_zombie_of_yours_and_never_blocks(string type, bool offered)
    {
        var game = Start();
        var it = Grave(game, "Gravecrawler");
        Grave(game, Body("Dead", type: "Zombie"));
        var foe = Foe(game, type: "Zombie");
        Assert.False(For(game, it, "{B}"));
        var mine = Mine(game, type: type);
        Assert.Equal((offered, false), (For(game, it, "{B}"), For(game, it, "{R}")));
        if (!offered) it = Play(game, "Gravecrawler", "{B}");
        else
        {
            As(game, it, "{B}", settle: false);
            game.MoveToZone(mine, Zone.Hand);
            Settle(game);
        }
        Assert.Equal((Zone.Battlefield, "2/1"), (In(game, it), PT(game, it)));
        Turn(game, P1);
        Fight(game, [foe], (it, foe));
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void Omniscience_casts_from_your_hand_alone_for_nothing_but_the_additional_costs()
    {
        var game = Start(new Do("P1", number: 3));
        var (ox, voice, blaze) = (Held(game, Creature("Ox", 5, 5, cost: "{5}{R}")), Held(game, "Tormenting Voice"), Held(game, "Blaze"));
        Assert.False(For(game, ox, ""));
        Play(game, "Omniscience", "{7}{U}{U}{U}");
        var buried = Grave(game, "Think Twice");
        var theirs = Held(game, Trick(type: "Instant"), P1);
        Assert.Equal((true, false, false), (For(game, ox, ""), For(game, buried, ""), For(game, theirs, "", by: P1)));
        As(game, ox, "");
        Assert.Equal((Zone.Battlefield, true), (In(game, ox), For(game, voice, "")));
        As(game, blaze, "");
        Assert.Equal((Zone.Graveyard, 20), (In(game, blaze), Life(game, P1)));
        Assert.False(For(game, voice, ""));
        var junk = Junk(game);
        As(game, voice, "");
        Assert.Equal((Zone.Graveyard, 2), (In(game, junk), Hand(game)));
        var late = Held(game, Creature("Cow"));
        Turn(game, P1);
        Assert.False(For(game, late, ""));
    }

    [Theory]
    [InlineData("Human", "4/4", "Mine,Other", "Foe")]
    [InlineData("Bear", "2/2", "Other", "")]
    public void Bonds_of_Faith_strengthens_a_human_and_holds_back_all_others(string type, string size, string attacks, string blocks)
    {
        var game = Start();
        var (mine, other, foe) = (Mine(game, type: type), Mine(game, name: "Other"), Foe(game, type: type));
        Say(game, "target", "Mine");
        Play(game, "Bonds of Faith", "{1}{W}");
        Shot(game, "Bonds of Faith", "{1}{W}", "Foe");
        Assert.Equal((size, size), (PT(game, mine), PT(game, foe)));
        Assert.Equal(attacks, Declare(game, mine, other));
        Assert.Equal(blocks, Blocks(game, (foe, other)));
    }

    [Theory]
    [InlineData("City of Solitude", "{2}{G}", false)]
    [InlineData("Dosan the Falling Leaf", "{1}{G}{G}", true)]
    public void City_of_Solitude_and_Dosan_the_Falling_Leaf_let_players_act_only_in_their_own_turns(string card, string mana, bool abilities)
    {
        var game = Start(new Do("P1"), new Do("P0"));
        var (mine, theirs) = (Held(game, "Shock"), Held(game, "Shock", P1));
        var (pinger, foe) = (Put(game, "Prodigal Sorcerer"), Put(game, "Prodigal Sorcerer", P1));
        Assert.True(For(game, theirs, "{R}", by: P1));
        Play(game, card, mana);
        var (forest, plains) = (Put(game, "Forest"), Put(game, "Plains", P1));
        string Open() => string.Join(",", new[] { For(game, mine, "{R}"), Offered(game, pinger), TapsFor(game, forest) == "G", For(game, theirs, "{R}", by: P1), Offered(game, foe, by: P1), TapsFor(game, plains) == "W" }.Select(x => x ? 1 : 0));
        Assert.Equal(abilities ? "1,1,1,0,1,1" : "1,1,1,0,0,0", Open());
        Turn(game, P1);
        Assert.Equal(abilities ? "0,1,1,1,1,1" : "0,0,0,1,1,1", Open());
    }

    [Theory]
    [InlineData("Grand Abolisher")]
    [InlineData("Myrel, Shield of Argive")]
    public void Grand_Abolisher_and_Myrel_keep_the_mana_abilities_of_their_creatures_and_artifacts_back(string card)
    {
        var game = Start();
        var (elves, ingot, land) = (Put(game, "Llanowar Elves", P1), Put(game, "Darksteel Ingot", P1), Put(game, "Forest", P1));
        var mine = Put(game, "Llanowar Elves");
        Put(game, card);
        Assert.Equal(("", "", "G", "G"), (TapsFor(game, elves), TapsFor(game, ingot), TapsFor(game, land), TapsFor(game, mine)));
        Turn(game, P1);
        Assert.Equal(("G", "G"), (TapsFor(game, elves), TapsFor(game, land)));
    }

    [Theory]
    [InlineData("{1}{G}", "{G}", 0)]
    [InlineData("{G}{W}", "{1}{G}", 0)]
    [InlineData("{1}{G}", "{1}{R}", 2)]
    [InlineData("{2}", "{2}", 2)]
    public void Well_Laid_Plans_prevents_damage_between_creatures_that_share_a_color(string mine, string foe, int damage)
    {
        var game = Start();
        Play(game, "Well-Laid Plans", "{2}{U}");
        var (one, two) = (Mine(game, 2, 5, cost: mine), Foe(game, 2, 5, cost: foe));
        Declare(game, one);
        Blocks(game, (two, one));
        Strike(game);
        Assert.Equal((damage, damage), (Damage(game, one), Damage(game, two)));
        Hit(game, two, two, 1);
        Hit(game, one, P1, 2, false);
        Hit(game, Charm(game, cost: foe), two, 1);
        Assert.Equal((damage + 2, 18), (Damage(game, two), Life(game, P1)));
    }

    [Fact]
    public void Mesa_Lynx_is_tougher_in_turns_other_than_yours()
    {
        var game = Start();
        var it = Play(game, "Mesa Lynx", "{1}{W}");
        Assert.Equal("2/1", PT(game, it));
        Turn(game, P1);
        Assert.Equal("2/3", PT(game, it));
        game.Emit(new ControlChanged(it, P1));
        Assert.Equal("2/1", PT(game, it));
        Turn(game, P0);
        Assert.Equal("2/3", PT(game, it));
    }

    [Theory]
    [InlineData("Foe", false, "20:16")]
    [InlineData("Mine", false, "16:20")]
    [InlineData("Foe", true, "16:20")]
    public void Treacherous_Link_deals_the_damage_to_the_controller_of_the_enchanted_creature(string on, bool taken, string lives)
    {
        var game = Start();
        var (mine, foe, source) = (Mine(game), Foe(game), Mine(game, name: "Source"));
        Say(game, "target", on);
        Play(game, "Treacherous Link", "{1}{B}");
        var linked = on == "Foe" ? foe : mine;
        if (taken) game.Emit(new ControlChanged(foe, P0));
        Hit(game, source, linked, 4);
        Assert.Equal((lives, 0, Zone.Battlefield), (Lives(game), Damage(game, linked), In(game, linked)));
        Hit(game, linked, source, 1);
        Assert.Equal((lives, 1), (Lives(game), Damage(game, source)));
    }

    [Fact]
    public void On_Serras_Wings_makes_a_flying_lifelinking_vigilant_legend()
    {
        var game = Start();
        var (mine, twin) = (Mine(game), Mine(game));
        Say(game, "target", "Mine");
        Play(game, "On Serra's Wings", "{3}{W}");
        var winged = PT(game, mine) == "3/3" ? mine : twin;
        Assert.Equal(("3/3 Flying,Lifelink,Vigilance", true, 2), (Is(game, winged), Now(game, winged).Supertypes.Contains("Legendary"), On(game, "Mine")));
        Assert.Equal(("2/2", false), (PT(game, winged == mine ? twin : mine), Now(game, winged == mine ? twin : mine).Supertypes.Contains("Legendary")));
        Put(game, Legend("Mine", "{2}"), P0);
        Settle(game);
        Assert.Equal(2, On(game, "Mine"));
    }

    [Fact]
    public void Anti_Magic_Aura_keeps_spells_and_other_auras_off_but_not_abilities()
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game), Foe(game));
        var (strength, blade) = (Wear(game, "Holy Strength", mine), Wear(game, "Bonesplitter", mine));
        var it = Play(game, "Anti-Magic Aura", "{2}{U}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, "4/2"), (In(game, it), In(game, strength), PT(game, mine)));
        Shot(game, "Shock", "{R}", "");
        Assert.DoesNotContain("Mine", Offer(game, "target"));
        Assert.Contains("Foe", Offer(game, "target"));
        var pinger = Put(game, "Prodigal Sorcerer");
        Say(game, "target", "Mine");
        Use(game, pinger);
        Assert.Equal(1, Damage(game, mine));
        game.MoveToZone(foe, Zone.Exile);
        game.MoveToZone(pinger, Zone.Exile);
        Assert.False(For(game, Held(game, "Holy Strength"), "{W}"));
    }

    [Fact]
    public void Consecrate_Land_keeps_a_land_from_destruction_and_other_auras()
    {
        var game = Start(new Do("Forest"));
        var forest = Put(game, "Forest");
        var growth = Wear(game, "Wild Growth", forest);
        var it = Play(game, "Consecrate Land", "{W}");
        Assert.Equal((Zone.Battlefield, Zone.Graveyard, true), (In(game, it), In(game, growth), Has(game, forest, "Indestructible")));
        As(game, "Stone Rain", "{2}{R}");
        Assert.Equal(Zone.Battlefield, In(game, forest));
        Assert.Equal(Zone.Graveyard, In(game, As(game, "Wild Growth", "{G}")));
        game.MoveToZone(it, Zone.Graveyard);
        As(game, "Stone Rain", "{2}{R}");
        Assert.Equal(Zone.Graveyard, In(game, forest));
    }

    [Theory]
    [InlineData("Archetype of Imagination", "{4}{U}{U}", "Flying", "Jump", "{U}")]
    [InlineData("Archetype of Endurance", "{6}{G}{G}", "Hexproof", "Ranger's Guile", "{G}")]
    [InlineData("Archetype of Aggression", "{1}{R}{R}", "Trample", "Brute Strength", "{1}{R}")]
    public void Archetype_gives_yours_a_keyword_that_theirs_lose_and_cannot_gain(string card, string mana, string keyword, string spell, string cost)
    {
        var game = Start();
        var (mine, foe, plain) = (Mine(game), Foe(game, keywords: keyword), Foe(game, name: "Plain"));
        Assert.Equal((false, true), (Has(game, mine, keyword), Has(game, foe, keyword)));
        var it = Play(game, card, mana);
        string Who() => string.Concat(new[] { it, mine, foe, plain }.Select(x => Has(game, x, keyword) ? 1 : 0));
        Assert.Equal("1100", Who());
        Shot(game, spell, cost, "Plain", P1);
        Count(game, plain, keyword.ToLowerInvariant(), 1);
        Assert.Equal("1100", Who());
        Count(game, plain, keyword.ToLowerInvariant(), -1);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((false, true, false), (Has(game, mine, keyword), Has(game, foe, keyword), Has(game, plain, keyword)));
    }

    [Theory]
    [InlineData(true, "3/2", true)]
    [InlineData(false, "1/2", false)]
    public void Goblin_Blast_Runner_runs_once_you_sacrificed_a_permanent_this_turn(bool yours, string size, bool menace)
    {
        var game = Start();
        var who = yours ? P0 : P1;
        var seer = Put(game, "Viscera Seer", who);
        Put(game, Body("Fodder"), who);
        Use(game, seer, by: who);
        var it = Play(game, "Goblin Blast-Runner", "{R}");
        Assert.Equal((size, menace), (PT(game, it), Has(game, it, "Menace")));
        Turn(game, P1);
        Assert.Equal(("1/2", false), (PT(game, it), Has(game, it, "Menace")));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Graveyard)]
    public void Stasis_skips_everyones_untap_step_while_its_upkeep_is_paid(bool pays, Zone zone)
    {
        var game = Start(new Do(yes: pays));
        var it = Play(game, "Stasis", "{1}{U}");
        var (mine, foe, island) = (Stone(game), Stone(game, P1), Put(game, "Island"));
        Tire(game, mine, foe);
        Plays(game, P1, []);
        Assert.Equal(("TT", Zone.Battlefield), (Turned(game, mine, foe), In(game, it)));
        Plays(game, P0, []);
        Assert.Equal(("TT", zone, pays), (Turned(game, mine, foe), In(game, it), Tapped(game, island)));
        Plays(game, P1, []);
        Assert.Equal(pays ? "TT" : "TU", Turned(game, mine, foe));
        Plays(game, P0, []);
        Assert.Equal((pays ? "TT" : "UU", Zone.Graveyard), (Turned(game, mine, foe), In(game, it)));
    }

    [Fact]
    public void Eon_Hub_skips_everyones_upkeep()
    {
        var game = Start();
        Put(game, "Phyrexian Arena");
        Put(game, "Phyrexian Arena", P1);
        Plays(game, P1, []);
        Plays(game, P0, []);
        Assert.Equal("19:19", Lives(game));
        game.Emit(new StepBegan(Step.Main1, P0));
        Play(game, "Eon Hub", "{5}");
        foreach (var who in new[] { P1, P0 })
        {
            Plays(game, who, []);
            Assert.Equal((0, 1), (game.StepsBegunThisTurn(Step.Upkeep), game.StepsBegunThisTurn(Step.Draw)));
        }
        Assert.Equal("19:19", Lives(game));
    }

    [Theory]
    [InlineData(2, false, true, "Hipparion", false)]
    [InlineData(3, true, true, "Hipparion", true)]
    [InlineData(3, true, false, "", false)]
    [InlineData(3, false, true, "", false)]
    public void Hipparion_pays_to_block_power_three_or_more(int power, bool land, bool yes, string blocks, bool paid)
    {
        var game = Start(new Do(yes: yes));
        var it = Play(game, "Hipparion", "{1}{W}");
        var forest = land ? Put(game, "Forest") : default;
        var foe = Foe(game, power, 5);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal(blocks, Blocks(game, (it, foe)));
        if (land) Assert.Equal(paid, Tapped(game, forest));
    }

    [Theory]
    [InlineData("Stone", "Artifact")]
    [InlineData("Mine", "Creature")]
    public void Mold_Folk_eats_another_creature_or_an_artifact_to_grow(string food, string type)
    {
        var game = Start(new Do(food));
        var it = Play(game, "Mold Folk", "{1}{B}");
        Charm(game);
        Foe(game);
        Assert.False(Offered(game, it, "{1}"));
        var eaten = Put(game, Thing(food, "{1}", type), P0);
        Pay(game, it, "{1}");
        Assert.Equal((Zone.Graveyard, "2/2", 1, true), (In(game, eaten), PT(game, it), Counters(game, it), Has(game, it, "Lifelink")));
    }

    [Fact]
    public void Seeker_of_Slaanesh_has_the_opponent_attack_with_something()
    {
        var game = Start();
        var it = Play(game, "Seeker of Slaanesh", "{3}{R}");
        Assert.True(Has(game, it, "Haste"));
        var (foe, other) = (Foe(game, 1, 1), Foe(game, 1, 1, "Other"));
        Assert.Equal("", Declare(game));
        game.Emit(new CombatEnded());
        Turn(game, P1);
        Assert.Single(Declare(game).Split(',', StringSplitOptions.RemoveEmptyEntries));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Turn(game, P1);
        Assert.Equal("Other", Declare(game, other));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Turn(game, P1, Step.Untap, Step.Main1);
        Tire(game, other);
        Assert.Equal("Foe", Declare(game));
        game.Emit(new CombatEnded());
        Turn(game, P0);
        Turn(game, P1);
        Tire(game, foe, other);
        Assert.Equal("", Declare(game));
    }

    [Fact]
    public void Winged_Hive_Tyrant_gives_flying_and_haste_to_your_others_with_counters()
    {
        var game = Start();
        var (mine, charged, bare, foe) = (Mine(game), Mine(game, name: "Charged"), Mine(game, name: "Bare"), Foe(game));
        Count(game, mine, "+1/+1", 1);
        Count(game, charged, "charge", 1);
        Count(game, foe, "+1/+1", 1);
        var it = Play(game, "Winged Hive Tyrant", "{3}{U}{R}");
        Assert.Equal("4/4 Flying,Haste; 3/3 Flying,Haste; 2/2 Flying,Haste; 2/2; 3/3", Is(game, it, mine, charged, bare, foe));
        Count(game, charged, "charge", -1);
        Assert.Equal("2/2", Is(game, charged));
    }

    [Theory]
    [InlineData(false, "{3}", Zone.Hand)]
    [InlineData(true, "", Zone.Graveyard)]
    public void Bloodthorn_Flail_is_equipped_for_three_or_a_discarded_card(bool card, string mana, Zone zone)
    {
        var game = Start(new Do("Mine|Junk"));
        var (mine, _) = (Mine(game), Foe(game));
        var it = Play(game, "Bloodthorn Flail", "{B}");
        Assert.False(Offered(game, it, "{2}"));
        var junk = card ? Junk(game) : default;
        Pay(game, it, mana);
        Assert.Equal(("4/3", mine), (PT(game, mine), game.State.Object(it).AttachedTo.Value));
        if (card) Assert.Equal(zone, In(game, junk));
        Assert.DoesNotContain("Foe", Offer(game, "target") ?? "");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bloodthorn_Flail_asks_which_cost_when_both_can_be_paid(bool discards)
    {
        var game = Start(new Do("Mine|Junk", says: discards ? "discard" : "{3}"));
        Mine(game);
        var it = Play(game, "Bloodthorn Flail", "{B}");
        var junk = Junk(game);
        Pool(game, "{3}");
        var ways = Abilities(game, it);
        game.Take(ways.FirstOrDefault(x => x.Text.Contains(discards ? "discard" : "{3}", StringComparison.OrdinalIgnoreCase)) ?? ways[0], P0);
        Assert.Equal((discards ? Zone.Graveyard : Zone.Hand, discards ? 3 : 0), (In(game, junk), game.P0().Pool.Total));
    }

    [Fact]
    public void Mundas_Vanguard_taps_with_another_ally_to_strengthen_all_of_yours()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, type: "Ally"));
        var it = Play(game, "Munda's Vanguard", "{4}{W}");
        Assert.False(Offered(game, it));
        var ally = As(game, Body("Kin", type: "Kor Ally"), "{1}{G}");
        game.Emit(new Tapped(ally));
        Assert.False(Offered(game, it));
        game.Emit(new Untapped(ally));
        Pay(game, it, "{T}");
        Assert.Equal(("1,1,1,0", "TTU"), (Counted(game, "+1/+1", it, ally, mine, foe), Turned(game, it, ally, mine)));
    }

    [Theory]
    [InlineData(2, "5/5 Colorless Artifact Creature Golem")]
    [InlineData(1, "Colorless Artifact")]
    public void Rusted_Relic_is_a_golem_at_metalcraft(int stones, string looks)
    {
        var game = Start();
        Stone(game, P1);
        ObjectId last = default;
        for (var i = 0; i < stones; i++) last = Stone(game);
        var it = Play(game, "Rusted Relic", "{4}");
        Assert.Equal(looks, Looks(game, it));
        game.MoveToZone(last, Zone.Graveyard);
        Assert.Equal("Colorless Artifact", Looks(game, it));
    }

    [Theory]
    [InlineData(true, true, "3/4 Red Creature Goblin")]
    [InlineData(true, false, "2/2 Blue Red Creature Pirate Shapeshifter")]
    [InlineData(false, true, "2/2 Blue Red Creature Pirate Shapeshifter")]
    public void Protean_Raider_copies_any_creature_if_you_attacked(bool attacked, bool yes, string looks)
    {
        var game = Start(new Do("Foe", yes: yes));
        var (mine, foe) = (Mine(game), Foe(game, 3, 4, type: "Goblin", cost: "{1}{R}"));
        Count(game, foe, "+1/+1", 1);
        if (attacked) Fight(game, [mine]);
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal(looks, Looks(game, Play(game, "Protean Raider", "{1}{U}{R}")));
    }

    [Theory]
    [InlineData(3, 4)]
    [InlineData(2, 2)]
    public void Galvanic_Blast_deals_four_at_metalcraft(int stones, int damage)
    {
        var game = Start(new Do("P1"));
        Stone(game, P1);
        for (var i = 0; i < stones; i++) Stone(game);
        Play(game, "Galvanic Blast", "{R}");
        Assert.Equal(20 - damage, Life(game, P1));
        var foe = Foe(game, 1, 6);
        Shot(game, "Galvanic Blast", "{R}", "Foe");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("Both", "2,2,2,0,0")]
    [InlineData("White", "2,2,0,0,0")]
    [InlineData("Steel", "0,0,0,0,2")]
    public void Cleansing_Beam_hits_the_target_and_all_that_share_a_color_with_it(string at, string damage)
    {
        var game = Start(new Do(at));
        var all = new[] { Foe(game, 1, 5, "Both", cost: "{G}{W}"), Mine(game, 1, 5, "White", cost: "{W}"), Foe(game, 1, 5, "Green", cost: "{G}"), Foe(game, 1, 5, "Red", cost: "{R}"), Foe(game, 1, 5, "Steel", cost: "{2}") };
        Foe(game, 1, 5, "Iron", cost: "{2}");
        Play(game, "Cleansing Beam", "{4}{R}");
        Assert.Equal((damage, 0), (string.Join(",", all.Select(x => Damage(game, x))), game.State.Battlefield.Where(x => x.Card.Name == "Iron").Sum(x => x.Damage)));
    }

    [Theory]
    [InlineData("{B}{B}{B}", 1)]
    [InlineData("{2}{B}", 1)]
    [InlineData("{U}{B}{B}", 2)]
    [InlineData("{G}{B}{R}", 3)]
    public void Painful_Truths_draws_and_costs_life_by_the_colors_spent(string mana, int x)
    {
        var game = Start();
        As(game, "Painful Truths", mana);
        Assert.Equal((x, $"{20 - x}:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData(3, 0, "17:17")]
    [InlineData(2, 3, "17:20")]
    public void Feed_the_Infection_costs_a_corrupted_opponent_three_life(int theirs, int mine, string lives)
    {
        var game = Start();
        game.Emit(new PoisonChanged(P1, theirs));
        if (mine > 0) game.Emit(new PoisonChanged(P0, mine));
        Play(game, "Feed the Infection", "{3}{B}");
        Assert.Equal((3, lives), (Hand(game), Lives(game)));
    }

    [Fact]
    public void Light_from_Within_gives_each_creature_its_own_white_symbols()
    {
        var game = Start();
        var all = new[] { Mine(game, 1, 1, "A", cost: "{1}{W}{W}"), Mine(game, 1, 1, "B", cost: "{W/B}{W/B}{W/B}"), Mine(game, 1, 1, "C", cost: "{2}{G}"), Foe(game, 1, 1, cost: "{W}") };
        Play(game, "Light from Within", "{2}{W}{W}");
        Assert.Equal("3/3 4/4 1/1 1/1", string.Join(" ", all.Select(x => PT(game, x))));
    }

    [Fact]
    public void Dunedain_Rangers_are_tempted_by_lands_while_you_have_no_ring_bearer()
    {
        var game = Start();
        var it = Play(game, "Dúnedain Rangers", "{3}{G}");
        Enter(game, "Plains", P1);
        Assert.Equal(0, game.P0().RingTempted);
        PlayLand(game, "Forest");
        Assert.Equal((1, (ObjectId?)it), (game.P0().RingTempted, game.P0().RingBearer));
        Enter(game, "Forest");
        Assert.Equal(1, game.P0().RingTempted);
        game.MoveToZone(it, Zone.Hand);
        Enter(game, "Dúnedain Rangers");
        Enter(game, "Forest");
        Assert.Equal((2, 0), (game.P0().RingTempted, game.P1().RingTempted));
    }

    [Theory]
    [InlineData("{U}{U}{U}", 1)]
    [InlineData("{U}{U}{G}", 0)]
    [InlineData("{3}", 0)]
    public void Clockwork_Servant_draws_for_three_mana_of_one_color(string mana, int drawn)
    {
        var game = Start();
        As(game, "Clockwork Servant", mana);
        Assert.Equal(drawn, Hand(game));
        Enter(game, "Clockwork Servant");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData(true, false, 22)]
    [InlineData(true, true, 20)]
    [InlineData(false, false, 20)]
    public void Cautious_Survivor_gains_life_if_tapped_at_your_second_main_phase(bool tapped, bool untaps, int life)
    {
        var game = Start();
        var it = Play(game, "Cautious Survivor", "{3}{G}");
        if (tapped) Tire(game, it);
        game.Emit(new StepBegan(Step.Main2, P1));
        Settle(game);
        Assert.Equal(20, Life(game));
        game.Emit(new StepBegan(Step.Main2, P0));
        Assert.Equal(tapped ? 1 : 0, Waiting(game));
        if (untaps) game.Emit(new Untapped(it));
        Settle(game);
        Assert.Equal($"{life}:20", Lives(game));
    }

    [Theory]
    [InlineData("Entity Tracker", "{2}{U}", 1, 0)]
    [InlineData("Balemurk Leech", "{1}{B}", 0, 1)]
    public void Entity_Tracker_and_Balemurk_Leech_see_your_enchantments_and_fully_unlocked_rooms(string card, string mana, int drawn, int lost)
    {
        var game = Start();
        if (card == "Entity Tracker") Turn(game, P1);
        Play(game, card, mana);
        Turn(game, P0);
        Settle(game);
        void Seen(int times) => Assert.Equal((drawn * times, $"20:{20 - lost * times}"), (Hand(game), Lives(game)));
        Come(game, Thing("Charm", "{1}", "Enchantment"), P1);
        Come(game, Thing("Stone", "{1}", "Artifact"));
        Seen(0);
        Come(game, Thing("Charm", "{1}", "Enchantment"));
        Seen(1);
        var room = As(game, "Dazzling Theater // Prop Room", "{2}{W}");
        Seen(2);
        Unlock(game, room, "{3}{W}");
        Seen(3);
    }

    [Fact]
    public void Ripjaw_Raptor_draws_once_each_time_it_is_dealt_damage_even_lethal()
    {
        var game = Start();
        var it = Play(game, "Ripjaw Raptor", "{2}{G}{G}");
        var (one, two) = (Foe(game, 1, 5, "One"), Foe(game, 1, 5, "Two"));
        Hit(game, it, one, 1);
        Assert.Equal(0, Hand(game));
        Fight(game, [it], (one, it), (two, it));
        Assert.Equal((2, 1), (Damage(game, it), Hand(game)));
        Hit(game, one, it, 5);
        Assert.Equal((Zone.Graveyard, 2, 0), (In(game, it), Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Archmage_Emeritus_draws_for_instants_and_sorceries_you_cast_or_copy()
    {
        var game = Start(new Do("P1|Lightning Bolt"));
        Play(game, "Archmage Emeritus", "{2}{U}{U}");
        Spell(game, "{1}", "Creature");
        Spell(game, "{1}", "Instant", P1);
        Assert.Equal(0, Hand(game));
        Spell(game, "{1}", "Sorcery");
        Assert.Equal(1, Hand(game));
        As(game, "Lightning Bolt", "{R}", settle: false);
        As(game, "Twincast", "{U}{U}");
        Assert.Equal((4, 14), (Hand(game), Life(game, P1)));
    }

    [Fact]
    public void Phalanx_Leader_strengthens_all_of_yours_for_each_spell_of_yours_at_it()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "Phalanx Leader", "{W}{W}");
        Shot(game, "Giant Growth", "{G}", "Mine");
        Shot(game, "Giant Growth", "{G}", "Phalanx Leader", P1);
        Assert.Equal("0,0,0", Counted(game, "+1/+1", it, mine, foe));
        Shot(game, "Shock", "{R}", "Phalanx Leader");
        Assert.Equal(("1,1,0", Zone.Battlefield), (Counted(game, "+1/+1", it, mine, foe), In(game, it)));
    }

    [Fact]
    public void Camato_Scout_gets_landwalk_of_a_random_basic_land_type()
    {
        var types = new[] { ("Plains", "Plainswalk"), ("Island", "Islandwalk"), ("Swamp", "Swampwalk"), ("Mountain", "Mountainwalk"), ("Forest", "Forestwalk") };
        var seen = new HashSet<string>();
        for (var seed = 0; seed < 25; seed++)
        {
            var game = Start();
            for (var i = 0; i < seed; i++) game.Rng.Next(5);
            var it = As(game, "Camato Scout", "{1}{U}{U}");
            Assert.DoesNotContain(Of(game).Asked, x => x is ChooseOne);
            Assert.Equal("2/3", PT(game, it));
            var (land, walk) = Assert.Single(types, x => Has(game, it, x.Item2));
            if (!seen.Add(land)) continue;
            var foe = Foe(game);
            Turn(game, P1);
            Turn(game, P0);
            foreach (var (other, _) in types.Where(x => x.Item1 != land)) Put(game, other, P1);
            Put(game, land);
            Declare(game, it);
            Assert.Equal("Foe", Blocks(game, (foe, it)));
            Strike(game);
            Turn(game, P1);
            Turn(game, P0);
            Put(game, land, P1);
            Declare(game, it);
            Assert.Equal("", Blocks(game, (foe, it)));
        }
        Assert.Equal(5, seen.Count);
    }

    [Fact]
    public void Metamorphic_Alteration_makes_the_creature_a_copy_of_the_chosen_one_as_it_was()
    {
        var game = Start(new Do("Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 3, 4, type: "Goblin", cost: "{1}{R}", keywords: "Haste"));
        Count(game, mine, "+1/+1", 1);
        Count(game, foe, "+1/+1", 2);
        Say(game, "target", "Mine");
        var it = Play(game, "Metamorphic Alteration", "{1}{U}");
        Assert.Equal(("4/5 Red Creature Goblin", true, P0), (Looks(game, mine), Has(game, mine, "Haste"), Whose(game, mine)));
        Assert.Equal("Foe", Characteristics.AsCopied(game.State, game.State.Object(mine)).Card.Name);
        game.MoveToZone(foe, Zone.Exile);
        Settle(game);
        Assert.Equal("4/5 Red Creature Goblin", Looks(game, mine));
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("3/3 Green Creature Bear", Looks(game, mine));
    }

    [Fact]
    public void Due_Respect_taps_everything_that_enters_this_turn()
    {
        var game = Start();
        var before = Stone(game);
        Play(game, "Due Respect", "{1}{W}");
        Assert.Equal(1, Hand(game));
        var all = new[] { before, As(game, Body("Ox"), "{1}{G}"), PlayLand(game, "Forest"), Put(game, Thing("Gem", "{1}", "Artifact"), P1) };
        Assert.Equal("UTTT", Turned(game, all));
        Turn(game, P1);
        Assert.Equal("U", Turned(game, Stone(game)));
    }

    [Theory]
    [InlineData("{5}", "6/6")]
    [InlineData("{W}{W}{W}{W}{W}", "6/6")]
    [InlineData("{W}{4}", "6/6")]
    [InlineData("{W}{U}{3}", "4/4")]
    public void Steel_Exemplar_enters_with_counters_unless_two_colors_were_spent(string mana, string size)
    {
        var game = Start();
        var it = As(game, "Steel Exemplar", mana);
        Assert.Equal((size, true), (PT(game, it), Has(game, it, "Trample")));
        Assert.Equal("6/6", PT(game, Enter(game, "Steel Exemplar")));
    }

    [Fact]
    public void Patched_Plaything_is_small_only_when_cast_from_your_hand()
    {
        var game = Start();
        var it = Play(game, "Patched Plaything", "{2}{W}");
        Assert.Equal(("2/1", 2, true), (PT(game, it), Counters(game, it, "-1/-1"), Has(game, it, "DoubleStrike")));
        Assert.Equal("4/3", PT(game, Enter(game, "Patched Plaything")));
    }

    [Fact]
    public void Patched_Plaything_cast_from_the_graveyard_is_whole()
    {
        var game = Start();
        Put(game, "Karador, Ghost Chieftain");
        var it = As(game, Grave(game, "Patched Plaything"), "{2}{W}");
        Assert.Equal("4/3", PT(game, it));
    }

    [Fact]
    public void Uphill_Battle_taps_the_creatures_your_opponent_plays()
    {
        var game = Start();
        Play(game, "Uphill Battle", "{2}{R}");
        var mine = As(game, Body("Ox"), "{1}{G}");
        Turn(game, P1);
        var all = new[] { mine, As(game, Body("Cow"), "{1}{G}", by: P1), As(game, Thing("Gem", "{1}", "Artifact"), "{1}", by: P1), Foe(game) };
        Assert.Equal("UTUU", Turned(game, all));
    }

    [Theory]
    [InlineData("reach", "Reach")]
    [InlineData("vigilance", "Vigilance")]
    public void Flycatcher_Giraffid_enters_with_the_counter_of_your_choice(string says, string keyword)
    {
        var game = Start(new Do(says: says));
        var it = Play(game, "Flycatcher Giraffid", "{4}{G}");
        Assert.Equal(($"3/5 {keyword}", 1), (Is(game, it), Counters(game, it, says)));
        Count(game, it, says, -1);
        Assert.Equal("3/5", Is(game, it));
    }

    [Fact]
    public void Malicious_Eclipse_shrinks_all_and_exiles_what_dies_of_the_opponents_this_turn()
    {
        var game = Start();
        var (mine, foe, big, stone) = (Mine(game), Foe(game), Foe(game, 4, 4, "Big"), Stone(game, P1));
        Play(game, "Malicious Eclipse", "{1}{B}{B}");
        Assert.Equal(("Graveyard,Exile,Battlefield", "2/2"), (Zones(game, mine, foe, big), PT(game, big)));
        var late = Foe(game, name: "Late");
        Assert.Equal("2/2", PT(game, late));
        Dies(game, late);
        Dies(game, big);
        Dies(game, stone);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, late, big, stone));
        Turn(game, P1);
        var next = Foe(game);
        Dies(game, next);
        Assert.Equal(Zone.Graveyard, In(game, next));
    }

    [Fact]
    public void Kumanos_Blessing_exiles_what_the_enchanted_creature_damaged_this_turn()
    {
        var game = Start();
        var mine = Mine(game);
        var foes = Enumerable.Range(0, 4).Select(i => Foe(game, 1, 5, "Foe" + i)).ToArray();
        Turn(game, P1);
        Say(game, "target", "Mine");
        Play(game, "Kumano's Blessing", "{2}{R}");
        Hit(game, mine, foes[0], 1);
        Hit(game, foes[3], foes[1], 1);
        Hit(game, mine, foes[2], 1);
        Hit(game, mine, foes[3], 5);
        foreach (var foe in foes[..2]) Dies(game, foe);
        Assert.Equal("Exile,Graveyard,Battlefield,Exile", Zones(game, foes));
        Turn(game, P0);
        Dies(game, foes[2]);
        Assert.Equal(Zone.Graveyard, In(game, foes[2]));
    }

    [Fact]
    public void Containment_Priest_exiles_nontoken_creatures_that_were_not_cast()
    {
        var game = Start(new Do("Dead"));
        Turn(game, P1);
        var it = Play(game, "Containment Priest", "{1}{W}");
        var (dead, tome) = (Grave(game, Body("Dead")), Grave(game, Thing("Tome", "{1}", "Artifact")));
        Turn(game, P0);
        As(game, "Reanimate", "{B}");
        Assert.Equal((Zone.Battlefield, Zone.Exile), (In(game, it), In(game, dead)));
        game.MoveToZone(tome, Zone.Battlefield, P0);
        var (cast, theirs) = (As(game, Body("Ox"), "{1}{G}"), Foe(game));
        Assert.Equal("Battlefield,Battlefield,Exile", Zones(game, tome, cast, theirs));
        As(game, "Strike It Rich", "{R}");
        As(game, "Crawling Chorus", "{W}");
        Dies(game, game.State.Battlefield.Single(x => x.Card.Name == "Crawling Chorus").Id);
        Assert.Equal(1, Tokens(game).Count(x => x.Card.Types.Contains("Creature")));
    }

    [Fact]
    public void Absorbing_Man_and_Titania_double_the_damage_of_your_creatures()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game, 3, 9));
        var it = Play(game, "Absorbing Man and Titania", "{3}{R}{G}");
        Fight(game, [it]);
        Assert.Equal("20:12", Lives(game));
        Hit(game, mine, foe, 2);
        Hit(game, foe, P0, 3, false);
        Assert.Equal(("17:12", 4), (Lives(game), Damage(game, foe)));
        Shot(game, "Shock", "{R}", "P1");
        Assert.Equal("17:10", Lives(game));
    }

    [Fact]
    public void Fire_Servant_doubles_the_damage_of_your_red_instants_and_sorceries()
    {
        var game = Start();
        var it = Play(game, "Fire Servant", "{3}{R}{R}");
        var foe = Foe(game, 1, 9);
        Shot(game, "Shock", "{R}", "P1");
        Shot(game, "Shock", "{R}", "Foe");
        Assert.Equal(("20:16", 4), (Lives(game), Damage(game, foe)));
        Shot(game, "Shock", "{R}", "P0", P1);
        Hit(game, it, P1, 4);
        Shot(game, "Psionic Blast", "{2}{U}", "P1");
        Assert.Equal("16:8", Lives(game));
    }

    [Fact]
    public void Neriv_doubles_the_damage_of_creatures_that_came_this_turn()
    {
        var game = Start();
        var old = Mine(game);
        Turn(game, P1);
        Turn(game, P0);
        var it = Play(game, "Neriv, Heart of the Storm", "{1}{R}{W}{B}");
        Assert.True(Has(game, it, "Flying"));
        var (young, foe, stone) = (Mine(game, name: "Young"), Foe(game), Stone(game));
        Hit(game, old, P1, 2);
        Assert.Equal("20:18", Lives(game));
        Hit(game, young, P1, 2);
        Hit(game, it, P1, 1);
        Hit(game, stone, P1, 1, false);
        Hit(game, foe, P0, 2);
        Assert.Equal("18:11", Lives(game));
        Turn(game, P1);
        Hit(game, young, P1, 2);
        Assert.Equal("18:9", Lives(game));
    }

    [Fact]
    public void Thought_Reflection_doubles_each_of_your_draws()
    {
        var game = Start();
        Play(game, "Thought Reflection", "{4}{U}{U}{U}");
        Draws(game, 1);
        Draws(game, 1, P1);
        Assert.Equal((2, 1), (Hand(game), Hand(game, P1)));
        As(game, "Divination", "{2}{U}");
        Assert.Equal(6, Hand(game));
        Put(game, "Thought Reflection");
        Draws(game, 1);
        Assert.Equal(10, Hand(game));
    }

    static void Coin(Game game, bool won)
    {
        while (game.Rng.Copy().Next(2) == 0 != won) game.Rng.Next(2);
    }

    /// <summary>The next two coins come up like this.</summary>
    static void Coins(Game game, bool first, bool second)
    {
        for (; ; game.Rng.Next(2))
        {
            var next = game.Rng.Copy();
            if (next.Next(2) == 0 == first && next.Next(2) == 0 == second) return;
        }
    }

    [Theory]
    [InlineData(true, false, 3)]
    [InlineData(false, true, 3)]
    [InlineData(true, true, 3)]
    [InlineData(false, false, 0)]
    public void Krarks_Thumb_flips_two_coins_and_ignores_one(bool first, bool second, int drawn)
    {
        var game = Start(new Do(says: "win"));
        Play(game, "Krark's Thumb", "{2}");
        var box = Put(game, "Sorcerer's Strongbox");
        Coins(game, first, second);
        Pay(game, box, "{2}{T}");
        Assert.Equal((drawn, drawn == 0), (Hand(game), Landed(game, box)));
        var theirs = Put(game, "Sorcerer's Strongbox", P1);
        Coins(game, false, true);
        Use(game, theirs, by: P1);
        Assert.Equal(0, Hand(game, P1));
    }

    [Fact]
    public void Tainted_Remedy_turns_the_opponents_gains_into_losses()
    {
        var game = Start();
        Play(game, "Tainted Remedy", "{2}{B}");
        As(game, "Angel's Mercy", "{2}{W}{W}", by: P1);
        As(game, "Angel's Mercy", "{2}{W}{W}");
        Assert.Equal("27:13", Lives(game));
        var hawk = Foe(game, 2, 2, keywords: "Lifelink");
        Hit(game, hawk, P0, 2);
        Assert.Equal("25:11", Lives(game));
    }

    [Fact]
    public void Phytohydra_grows_by_the_damage_it_would_be_dealt()
    {
        var game = Start();
        var it = Play(game, "Phytohydra", "{2}{G}{W}{W}");
        var (foe, other) = (Foe(game, 3, 3, keywords: "FirstStrike"), Foe(game, 1, 9, "Other"));
        Fight(game, [it], (foe, it));
        Assert.Equal((3, 0, Zone.Graveyard), (Counters(game, it), Damage(game, it), In(game, foe)));
        Hit(game, other, it, 2);
        Hit(game, it, other, 2);
        Assert.Equal(("6/6", 2, 0), (PT(game, it), Damage(game, other), Damage(game, it)));
    }

    [Fact]
    public void Bilbo_makes_a_treasure_with_each_food_of_yours()
    {
        var game = Start(new Do("Big"));
        Play(game, "Bilbo, Fellow Conspirator", "{2}{G}");
        string Both(PlayerId who) => $"{On(game, "Food", who)}+{On(game, "Treasure", who)}";
        As(game, "Fierce Witchstalker", "{2}{G}{G}");
        Theirs(game, () => As(game, "Fierce Witchstalker", "{2}{G}{G}", by: P1));
        Assert.Equal(("1+1", "1+0"), (Both(P0), Both(P1)));
        Mine(game, 1, 4, "Big");
        Use(game, Put(game, "Witch's Oven"));
        Assert.Equal("3+3", Both(P0));
        As(game, "Strike It Rich", "{R}");
        As(game, "Thraben Inspector", "{W}");
        Assert.Equal("3+4", Both(P0));
    }

    [Theory]
    [InlineData("Thraben Inspector", "{W}")]
    [InlineData("Fierce Witchstalker", "{2}{G}{G}")]
    [InlineData("Strike It Rich", "{R}")]
    public void Academy_Manufactor_makes_one_of_each(string maker, string mana)
    {
        var game = Start();
        Play(game, "Academy Manufactor", "{3}");
        string All(PlayerId who) => $"{On(game, "Clue", who)}{On(game, "Food", who)}{On(game, "Treasure", who)}";
        As(game, maker, mana);
        Theirs(game, () => As(game, maker, mana, by: P1));
        Assert.Equal(("111", 1), (All(P0), Tokens(game, P1).Count));
        Put(game, "Academy Manufactor");
        As(game, maker, mana);
        Assert.Equal("444", All(P0));
        As(game, "Crawling Chorus", "{W}");
        Dies(game, game.State.Battlefield.Single(x => x.Card.Name == "Crawling Chorus").Id);
        Assert.Equal(("444", 13), (All(P0), Tokens(game).Count));
    }

    [Theory]
    [InlineData(0, 1, 1, 2, "19:20")]
    [InlineData(1, 1, 1, 2, "20:20")]
    [InlineData(0, 2, 1, 3, "19:20")]
    [InlineData(0, 1, 2, 3, "18:20")]
    public void Blood_Scrivener_draws_two_for_the_first_card_to_an_empty_hand(int held, int draws, int scriveners, int hand, string lives)
    {
        var game = Start();
        Play(game, "Blood Scrivener", "{1}{B}");
        for (var i = 1; i < scriveners; i++) Put(game, "Blood Scrivener");
        for (var i = 0; i < held; i++) Junk(game);
        Draws(game, draws);
        Draws(game, 1, P1);
        Assert.Equal((hand, 1, lives), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Rain_of_Gore_turns_life_from_spells_and_abilities_against_their_controller()
    {
        var game = Start(new Do("Foe"));
        Play(game, "Rain of Gore", "{B}{R}");
        As(game, "Angel's Mercy", "{2}{W}{W}");
        As(game, "Angel's Mercy", "{2}{W}{W}", by: P1);
        Assert.Equal("13:13", Lives(game));
        Put(game, "Soul Warden");
        var foe = Foe(game, 3, 3);
        Settle(game);
        Assert.Equal("12:13", Lives(game));
        As(game, "Swords to Plowshares", "{W}");
        Assert.Equal((Zone.Exile, "12:16"), (In(game, foe), Lives(game)));
        Hit(game, Mine(game, keywords: "Lifelink"), P1, 2);
        Assert.Equal("13:14", Lives(game));
    }

    [Fact]
    public void Temple_Altisaur_lets_one_damage_through_to_your_other_dinosaurs()
    {
        var game = Start();
        var (rex, other, bear, theirs) = (Mine(game, 2, 9, "Rex", "Dinosaur"), Mine(game, 2, 9, "Other", "Dinosaur"), Mine(game, 2, 9), Foe(game, 5, 9, type: "Dinosaur"));
        var (source, stone) = (Foe(game, 5, 9, "Source"), Stone(game, P1));
        var it = Play(game, "Temple Altisaur", "{4}{W}");
        foreach (var at in new[] { rex, bear, theirs, it }) Hit(game, source, at, 3);
        Assert.Equal((1, 3, 3, 3), (Damage(game, rex), Damage(game, bear), Damage(game, theirs), Damage(game, it)));
        Hit(game, stone, rex, 1);
        Assert.Equal(2, Damage(game, rex));
        Turn(game, P1);
        Turn(game, P0);
        Fight(game, [rex], (source, rex), (theirs, rex));
        Assert.Equal(2, Damage(game, rex));
    }

    [Fact]
    public void Callous_Giant_shrugs_off_three_damage_or_less_from_a_source()
    {
        var game = Start();
        var it = Play(game, "Callous Giant", "{4}{R}{R}");
        var (foe, other, mine) = (Foe(game, 3, 9), Foe(game, 2, 9, "Other"), Mine(game));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal((0, Zone.Battlefield), (Damage(game, it), In(game, it)));
        Hit(game, foe, mine, 1);
        Assert.Equal(1, Damage(game, mine));
        Hit(game, foe, it, 4);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Aven_Mindcensor_shows_the_opponent_only_the_top_four_cards()
    {
        var game = Start();
        Turn(game, P1);
        var it = Play(game, "Aven Mindcensor", "{2}{W}");
        Assert.True(Has(game, it, "Flying"));
        var theirs = Deck(game, "Ox:3 Ox:3 Ox:3 Swamp Mountain", P1);
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal((Zone.Battlefield, true, "Swamp"), (In(game, theirs[3]), Shuffled(game, P1), Offer(game, who: P1)?.Split(',').Distinct().Single() ?? "Swamp"));
        Deck(game, "Ox:3 Ox:3 Ox:3 Ox:3 Mountain", P1);
        As(game, "Rampant Growth", "{1}{G}", by: P1);
        Assert.Equal(1, game.State.Battlefield.Count(x => x.Controller == P1));
        Turn(game, P0);
        var mine = Deck(game, "Ox:3 Ox:3 Ox:3 Ox:3 Mountain");
        Say(game, "search", "Mountain");
        As(game, "Rampant Growth", "{1}{G}");
        Assert.Equal(Zone.Battlefield, In(game, mine[4]));
    }

    [Fact]
    public void Alms_Collector_splits_the_opponents_draw_of_two_or_more()
    {
        var game = Start();
        Turn(game, P1);
        Play(game, "Alms Collector", "{3}{W}");
        As(game, "Divination", "{2}{U}", by: P1);
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Draws(game, 1, P1);
        Assert.Equal((1, 2), (Hand(game), Hand(game, P1)));
        Turn(game, P0);
        As(game, "Divination", "{2}{U}");
        Assert.Equal((3, 2), (Hand(game), Hand(game, P1)));
        Say(game, "target", "P1");
        As(game, "Inspiration", "{3}{U}");
        Assert.Equal((4, 3), (Hand(game), Hand(game, P1)));
    }

    [Fact]
    public void Angel_of_Suffering_mills_twice_the_damage_instead()
    {
        var game = Start();
        var it = Play(game, "Angel of Suffering", "{3}{B}{B}");
        Assert.True(Has(game, it, "Flying"));
        Hit(game, Foe(game), P0, 3);
        Hit(game, it, P1, 1, false);
        Assert.Equal(("20:19", 34, 6, 40), (Lives(game), Library(game), game.P0().Graveyard.Count, Library(game, P1)));
        Gain(game, -2);
        Assert.Equal((18, 34), (Life(game), Library(game)));
    }

    [Theory]
    [InlineData(2, 0, true)]
    [InlineData(1, 1, false)]
    [InlineData(0, 2, false)]
    public void Security_Rhox_costs_RG_from_treasures_alone(int treasures, int lands, bool offered)
    {
        var game = Start(new Do(says: "{R}{G}"));
        var it = Held(game, "Security Rhox");
        Assert.False(For(game, it, "{R}{G}"));
        for (var i = 0; i < treasures; i++) Treasure(game);
        for (var i = 0; i < lands; i++) Put(game, "Taiga");
        Assert.Equal(offered, For(game, it, ""));
        As(game, it, offered ? "" : "{2}{R}{G}");
        Assert.Equal((Zone.Battlefield, offered ? 0 : treasures, "5/4"), (In(game, it), On(game, "Treasure"), PT(game, it)));
    }

    [Fact]
    public void Outmaneuver_sends_the_damage_of_X_blocked_creatures_past_their_blockers()
    {
        var game = Start();
        var (mine, other, free) = (Mine(game, 3, 3), Mine(game, 2, 2, "Other"), Mine(game, 1, 1, "Free"));
        var (foe, second) = (Foe(game, 1, 5), Foe(game, 1, 5, "Second"));
        Declare(game, mine, other, free);
        Blocks(game, (foe, mine), (second, other));
        Say(game, "target", "Mine");
        As(game, "Outmaneuver", "{1}{R}");
        Assert.Equal("Mine,Other", Offer(game, "target"));
        Strike(game);
        Assert.Equal((16, 0, 2, 1), (Life(game, P1), Damage(game, foe), Damage(game, second), Damage(game, mine)));
    }

    [Fact]
    public void Disarm_takes_every_equipment_off_the_target()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var (one, two, aura, kept) = (Wear(game, "Bonesplitter", foe, P1), Wear(game, "Loxodon Warhammer", foe), Wear(game, "Holy Strength", foe), Wear(game, "Bonesplitter", mine));
        Assert.Equal("8/4", PT(game, foe));
        Play(game, "Disarm", "{U}");
        Assert.Equal(("3/4", "4/2", "Battlefield,Battlefield,Battlefield"), (PT(game, foe), PT(game, mine), Zones(game, one, two, aura)));
        Assert.Equal((null, null), (game.State.Object(one).AttachedTo, game.State.Object(two).AttachedTo));
        Assert.Equal((P1, P0), (Whose(game, one), Whose(game, two)));
    }

    [Theory]
    [InlineData("Ox", "Graveyard")]
    [InlineData("Carnage Tyrant", "Battlefield")]
    public void Render_Silent_counters_and_silences_the_controller_for_the_turn(string spell, string zone)
    {
        var game = Start(new Do(spell));
        Turn(game, P1);
        var cast = spell == "Ox" ? As(game, Body("Ox"), "{1}{G}", by: P1, settle: false) : As(game, spell, "{4}{G}{G}", by: P1, settle: false);
        var (mine, theirs) = (Held(game, Trick(type: "Instant")), Held(game, Trick(type: "Instant"), P1));
        Assert.True(For(game, theirs, "{1}", by: P1));
        Play(game, "Render Silent", "{W}{U}{U}");
        Assert.Equal((zone, false, true), ($"{In(game, cast)}", For(game, theirs, "{1}", by: P1), For(game, mine, "{1}")));
        Assert.True(Offered(game, Put(game, "Prodigal Sorcerer", P1), by: P1));
        Turn(game, P0);
        Assert.True(For(game, theirs, "{1}", by: P1));
    }

    [Theory]
    [InlineData("Lava Spike", "P0", true)]
    [InlineData("Lightning Bolt", "P0", true)]
    [InlineData("Lightning Bolt", "Mine", false)]
    public void Rebound_turns_a_spell_that_targets_only_a_player_on_another_player(string spell, string at, bool offered)
    {
        var game = Start();
        Mine(game);
        Foe(game);
        var rebound = Held(game, "Rebound");
        Turn(game, P1);
        Say(game, "target", at, P1);
        As(game, spell, "{R}", by: P1, settle: false);
        Assert.Equal(offered, For(game, rebound, "{1}{U}"));
        if (offered) Play(game, "Rebound", "{1}{U}");
        else Settle(game);
        Assert.Equal(offered ? "20:17" : "20:20", Lives(game));
        Assert.DoesNotContain(Offers(game), x => x.Contains("Foe") || x.Contains("Mine"));
    }

    [Theory]
    [InlineData("A A B C D E F", 6, 1)]
    [InlineData("A A B C D E F G", 6, 2)]
    [InlineData("A A B", 2, 1)]
    public void Behold_the_Sinister_Six_returns_up_to_six_creature_cards_of_different_names(string grave, int back, int left)
    {
        var game = Start(new Do("A|B|C|D|E|F|G"));
        foreach (var name in grave.Split(' ')) Grave(game, Body(name));
        Grave(game, Body("H"), P1);
        Play(game, "Behold the Sinister Six!", "{6}{B}");
        var names = Board(game).Split(',');
        Assert.Equal((back, back, left + 1), (names.Length, names.Distinct().Count(), game.P0().Graveyard.Count));
        Assert.DoesNotContain(Offers(game), x => x.Contains('H'));
    }

    [Fact]
    public void Deaths_Duet_returns_two_creature_cards()
    {
        var game = Start(new Do("A|B"));
        Grave(game, Body("A"));
        Grave(game, Trick());
        Grave(game, Body("Theirs"), P1);
        Assert.False(For(game, Held(game, "Death's Duet"), "{2}{B}"));
        Grave(game, Body("B"));
        Grave(game, Body("C"));
        Play(game, "Death's Duet", "{2}{B}");
        Assert.Equal(("A,B,Death's Duet", "C,Death's Duet,Trick"), (HandOf(game), GraveOf(game)));
    }

    [Theory]
    [InlineData("P1", 3, "A,B")]
    [InlineData("P1", 4, "A,B")]
    [InlineData("P1", 1, "A")]
    [InlineData("P0", 3, "A,B")]
    public void Split_the_Party_returns_half_the_creatures_rounded_up(string at, int count, string back)
    {
        var game = Start(new Do("A|B|C|D"), new Do("D|C|B|A"));
        var who = at == "P0" ? P0 : P1;
        foreach (var name in "A B C D".Split(' ').Take(count)) Put(game, Body(name), who);
        Stone(game, who);
        Put(game, Body("Else"), who == P0 ? P1 : P0);
        Say(game, "target", at);
        Play(game, "Split the Party", "{3}{U}{U}");
        Assert.Equal((back, string.Join(",", new[] { "C", "D", "Stone" }.Where(x => x == "Stone" || count == 4 || count == 3 && x == "C"))), (HandOf(game, who), Board(game, who)));
        Assert.Equal("Else", Board(game, who == P0 ? P1 : P0));
    }

    [Theory]
    [InlineData("C|A", 2)]
    [InlineData("A|C", 2)]
    [InlineData("", 0)]
    public void Drafnas_Restoration_puts_artifact_cards_on_top_in_the_order_you_like(string picks, int count)
    {
        var game = Start(new Do(picks));
        foreach (var name in new[] { "A", "B", "C" }) Grave(game, Thing(name, "{1}", "Artifact"), P1);
        Grave(game, Thing("D", "{1}", "Artifact"));
        Grave(game, Trick(), P1);
        Of(game).Says = (state, x) => x is not ChooseTargets ask ? null : ask.Candidates.Any(y => y.IsPlayer) ? DecisionResponse.Of(ask.Candidates.Where(y => y.IsPlayer && y.Player == P1))
            : DecisionResponse.Of(ask.Candidates.Where(y => picks.Split('|').Contains(Name(state, y))).OrderBy(y => Array.IndexOf(picks.Split('|'), Name(state, y))).Take(ask.Max));
        Play(game, "Drafna's Restoration", "{U}");
        var top = game.P1().Library.Take(count).Select(x => game.State.Object(x).Card.Name).ToList();
        Assert.Equal((picks, 40 + count, 4 - count, 2), (string.Join("|", top), Library(game, P1), game.P1().Graveyard.Count, game.P0().Graveyard.Count));
        Assert.DoesNotContain(Offers(game), x => x.Contains('D') || x.Contains("Trick"));
    }

    [Fact]
    public void Selective_Snare_returns_X_creatures_of_the_type_you_choose()
    {
        var game = Start(new Do("Foe|Mine|Bear", says: "Goblin"));
        var (foe, mine, third, bear) = (Foe(game, type: "Goblin Rogue"), Mine(game, type: "Goblin"), Foe(game, name: "Third", type: "Goblin"), Foe(game, name: "Bear"));
        As(game, "Selective Snare", "{2}{U}");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, foe, mine, third, bear));
        Assert.Equal((1, 1), (Hand(game), Hand(game, P1)));
        Assert.DoesNotContain("Bear", Offer(game));
    }

    [Fact]
    public void Runic_Repetition_returns_an_exiled_flashback_card_of_yours()
    {
        var game = Start();
        var (mine, plain, theirs) = (Exiled(game, "Think Twice"), Exiled(game, "Shock"), Exiled(game, "Faithless Looting", P1));
        Play(game, "Runic Repetition", "{2}{U}");
        Assert.Equal("Hand,Exile,Exile", Zones(game, mine, plain, theirs));
        Assert.False(For(game, Held(game, "Runic Repetition"), "{2}{U}"));
    }

    [Theory]
    [InlineData(2, "Two")]
    [InlineData(3, "Three")]
    [InlineData(0, "Zero")]
    public void Stir_the_Grave_returns_a_creature_card_of_mana_value_X_or_less(int x, string back)
    {
        var game = Start(new Do("Three|Two|Zero"));
        Grave(game, Body("Three", cost: "{2}{G}"));
        Grave(game, Body("Two", cost: "{1}{G}"));
        Grave(game, Body("Zero", cost: "{0}"));
        Grave(game, Trick(name: "Rite"));
        Grave(game, Body("Theirs", cost: "{0}"), P1);
        As(game, "Stir the Grave", $"{{{x}}}{{B}}");
        Assert.Equal(back, Board(game));
        Assert.DoesNotContain(Offers(game), o => o.Contains("Theirs") || o.Contains("Rite") || x == 2 && o.Contains("Three"));
    }

    [Fact]
    public void Shadow_of_the_Grave_returns_all_you_cycled_or_discarded_this_turn()
    {
        var game = Start(new Do("Junk"));
        game.Discard(P0, Junk(game, name: "Yesterday"));
        Turn(game, P1);
        Turn(game, P0);
        var aven = Held(game, "Windcaller Aven");
        Pay(game, aven, "{U}", "");
        var junk = Junk(game);
        As(game, "Tormenting Voice", "{1}{R}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, aven, junk));
        Grave(game, Trick(name: "Milled"));
        game.Discard(P1, Junk(game, P1, "Theirs"));
        Play(game, "Shadow of the Grave", "{1}{B}");
        Assert.Equal(("Forest,Forest,Forest,Junk,Windcaller Aven", "Milled,Shadow of the Grave,Tormenting Voice,Yesterday", "Theirs"), (HandOf(game), GraveOf(game), GraveOf(game, P1)));
    }

    [Theory]
    [InlineData("Mine", "Battlefield,Hand,Hand,Battlefield,Battlefield")]
    [InlineData("Foe", "Hand,Battlefield,Battlefield,Battlefield,Battlefield")]
    [InlineData("Free", "Battlefield,Battlefield,Battlefield,Battlefield,Battlefield")]
    public void Trial_returns_what_blocks_or_is_blocked_by_the_target(string at, string zones)
    {
        var game = Start(new Do(at));
        var (mine, foe, second, free, idle) = (Mine(game), Foe(game), Foe(game, name: "Second"), Mine(game, name: "Free"), Foe(game, name: "Idle"));
        Declare(game, mine, free);
        Blocks(game, (foe, mine), (second, mine));
        As(game, "Trial // Error", "{W}{U}");
        Assert.Equal(zones, Zones(game, mine, foe, second, free, idle));
    }

    [Theory]
    [InlineData("{1}{G}{W}", true)]
    [InlineData("{1}{G}{G}", false)]
    public void Error_counters_a_multicolored_spell(string cost, bool offered)
    {
        var game = Start();
        var error = Held(game, "Trial // Error");
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: cost), cost, by: P1, settle: false);
        Assert.Equal(offered, For(game, error, "{U}{B}"));
        if (offered) As(game, error, "{U}{B}");
        else Settle(game);
        Assert.Equal(offered ? Zone.Graveyard : Zone.Battlefield, In(game, ox));
    }

    [Fact]
    public void Run_Away_Together_returns_two_creatures_of_different_controllers()
    {
        var game = Start(new Do("Mine|Other|Foe"));
        var (mine, other) = (Mine(game), Mine(game, name: "Other"));
        Assert.False(For(game, Held(game, "Run Away Together"), "{1}{U}"));
        var (foe, second) = (Foe(game), Foe(game, name: "Second"));
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(foe, P0));
        Play(game, "Run Away Together", "{1}{U}");
        Assert.Equal("Hand,Hand,Battlefield,Battlefield", Zones(game, mine, other, foe, second));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Run_Away_Together_looks_at_the_controllers_again_as_it_resolves(bool taken)
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game));
        As(game, "Run Away Together", "{1}{U}", settle: false);
        if (taken) game.Emit(new ControlChanged(foe, P0));
        Settle(game);
        Assert.Equal(taken ? "Battlefield,Battlefield" : "Hand,Hand", Zones(game, mine, foe));
    }

    [Fact]
    public void Soulquake_returns_all_creatures_and_creature_cards()
    {
        var game = Start();
        var (taken, mine, foe, stone) = (Foe(game, name: "Taken"), Mine(game), Foe(game), Stone(game));
        game.Emit(new ControlChanged(taken, P0));
        Grave(game, Body("Dead"));
        Grave(game, Body("Gone"), P1);
        Grave(game, Trick(), P1);
        Play(game, "Soulquake", "{3}{U}{U}{B}{B}");
        Assert.Equal(("Dead,Mine", "Foe,Gone,Taken", "Stone"), (HandOf(game), HandOf(game, P1), Board(game)));
        Assert.Equal(("Soulquake", "Trick"), (GraveOf(game), GraveOf(game, P1)));
    }

    [Fact]
    public void Hubris_returns_a_creature_and_the_auras_on_it()
    {
        var game = Start(new Do("Foe"));
        var (foe, mine) = (Foe(game), Mine(game));
        var all = new[] { foe, Wear(game, "Holy Strength", foe), Wear(game, "Flight", foe, P1), Wear(game, "Bonesplitter", foe, P1), Wear(game, "Flight", mine) };
        Play(game, "Hubris", "{1}{U}");
        Assert.Equal("Hand,Hand,Hand,Battlefield,Battlefield", Zones(game, all));
        Assert.Equal(("Holy Strength", "Flight,Foe"), (HandOf(game), HandOf(game, P1)));
    }

    [Theory]
    [InlineData("Rift Bolt")]
    [InlineData("Stone")]
    public void Venser_s_Diffusion_returns_a_nonland_permanent_or_a_suspended_card(string at)
    {
        var game = Start(new Do(at));
        var (stone, land, exiled) = (Stone(game, P1), Put(game, "Plains", P1), Exiled(game, "Shock", P1));
        Turn(game, P1);
        var bolt = As(game, "Rift Bolt", "{R}", "suspend", P1);
        Assert.Equal((Zone.Exile, 1), (In(game, bolt), Counters(game, bolt, "time")));
        Play(game, "Venser's Diffusion", "{2}{U}");
        Assert.Equal((Zone.Hand, "Rift Bolt,Stone"), (In(game, at == "Stone" ? stone : bolt), Offer(game)));
        Assert.Equal("Battlefield,Exile", Zones(game, land, exiled));
    }

    [Fact]
    public void Echoing_Return_returns_all_cards_of_the_name_from_your_graveyard()
    {
        var game = Start(new Do("Twin"));
        var all = new[] { Grave(game, Body("Twin")), Grave(game, Body("Twin")), Grave(game, Body("Twin")), Grave(game, Body("Ox")), Grave(game, Body("Twin"), P1) };
        Grave(game, Trick());
        Play(game, "Echoing Return", "{B}");
        Assert.Equal("Hand,Hand,Hand,Graveyard,Graveyard", Zones(game, all));
        Assert.DoesNotContain("Trick", Offer(game));
    }

    [Theory]
    [InlineData("attacking", "2,2,0,0")]
    [InlineData("blocking", "0,0,2,0")]
    public void Lava_Storm_hits_each_attacker_or_each_blocker(string says, string damage)
    {
        var game = Start(new Do(says: says));
        var all = new[] { Mine(game, 1, 5), Mine(game, 1, 5, "Other"), Foe(game, 1, 5), Foe(game, 1, 5, "Idle") };
        Declare(game, all[0], all[1]);
        Blocks(game, (all[2], all[0]));
        Play(game, "Lava Storm", "{3}{R}{R}");
        Assert.Equal(damage, string.Join(",", all.Select(x => Damage(game, x))));
    }

    [Theory]
    [InlineData("all enchantments", "Graveyard,Graveyard,Graveyard,Battlefield")]
    [InlineData("nonwhite", "Battlefield,Graveyard,Graveyard,Battlefield")]
    public void Essence_Filter_destroys_all_or_all_nonwhite_enchantments(string says, string zones)
    {
        var game = Start(new Do(says: says));
        var all = new[] { Charm(game), Charm(game, cost: "{G}"), Charm(game, P1, cost: "{U}"), Stone(game, P1) };
        Play(game, "Essence Filter", "{1}{G}{G}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Theory]
    [InlineData("lands", "Graveyard,Graveyard,Battlefield,Battlefield,Battlefield")]
    [InlineData("creatures", "Battlefield,Battlefield,Graveyard,Graveyard,Battlefield")]
    public void Catastrophe_destroys_all_lands_or_all_creatures_past_regeneration(string says, string zones)
    {
        var game = Start(new Do(says: says));
        var all = new[] { Put(game, "Forest"), Put(game, "Plains", P1), Mine(game), Put(game, "Drudge Skeletons", P1), Stone(game) };
        Tire(game, all[0], all[1]);
        Use(game, all[3], by: P1);
        Play(game, "Catastrophe", "{4}{W}{W}");
        Assert.Equal(zones, Zones(game, all));
    }

    [Fact]
    public void Scrounge_takes_the_artifact_card_the_opponent_chooses()
    {
        var game = Start(new Do("A|B"), new Do("B|A"));
        foreach (var name in new[] { "A", "B" }) Grave(game, Thing(name, "{2}", "Artifact"), P1);
        Grave(game, Trick(), P1);
        Grave(game, Thing("Mine", "{2}", "Artifact"));
        Play(game, "Scrounge", "{2}{B}");
        Assert.Equal(("B", "A,Trick", "A,B"), (Board(game), GraveOf(game, P1), Offer(game, who: P1)));
    }

    [Fact]
    public void Wild_Swing_destroys_one_of_its_three_targets_at_random()
    {
        var gone = new HashSet<string>();
        for (var seed = 0; seed < 20; seed++)
        {
            var game = Start(new Do("Foe|Plains|Stone"));
            for (var i = 0; i < seed; i++) game.Rng.Next(3);
            Foe(game);
            Stone(game);
            Charm(game, P1);
            Assert.False(For(game, Held(game, "Wild Swing"), "{3}{R}"));
            Put(game, "Plains", P1);
            Mine(game);
            As(game, "Wild Swing", "{3}{R}");
            Assert.Equal(4, game.State.Battlefield.Count());
            gone.Add(new[] { "Foe", "Plains", "Stone", "Charm", "Mine" }.Single(x => game.State.Battlefield.All(y => y.Card.Name != x)));
            Assert.DoesNotContain(Offers(game), x => x.Contains("Charm"));
        }
        Assert.Equal("Foe,Plains,Stone", string.Join(",", gone.Order()));
    }

    [Theory]
    [InlineData(4, "Mine")]
    [InlineData(3, "")]
    public void Intimidation_Bolt_keeps_all_but_its_target_from_attacking(int toughness, string attacks)
    {
        var game = Start(new Do("Mine"));
        var (mine, other, foe) = (Mine(game, 2, toughness), Mine(game, name: "Other"), Foe(game));
        Play(game, "Intimidation Bolt", "{1}{R}{W}");
        Assert.Equal(toughness == 4 ? 3 : 0, toughness == 4 ? Damage(game, mine) : 0);
        var late = Mine(game, name: "Late");
        Assert.Equal(attacks, toughness == 4 ? Declare(game, mine, other, late) : Declare(game, other, late));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
    }

    [Fact]
    public void Awe_for_the_Guilds_keeps_monocolored_creatures_from_blocking()
    {
        var game = Start();
        var attackers = Enumerable.Range(0, 4).Select(i => Mine(game, name: "Mine" + i)).ToArray();
        var (mono, gold, steel) = (Foe(game), Foe(game, name: "Gold", cost: "{G}{W}"), Foe(game, name: "Steel", cost: "{2}"));
        Play(game, "Awe for the Guilds", "{2}{R}");
        var late = Foe(game, name: "Late");
        Declare(game, attackers);
        Assert.Equal("Gold,Steel", Blocks(game, (mono, attackers[0]), (gold, attackers[1]), (steel, attackers[2]), (late, attackers[3])));
        Strike(game);
        Turn(game, P1);
        Turn(game, P0);
        Declare(game, Mine(game, name: "Next"));
        Assert.Equal("Late", Blocks(game, (late, game.State.Battlefield.Single(x => x.Attacking).Id)));
    }

    [Theory]
    [InlineData("Plains Island Swamp Mountain Forest", "{W}{U}{B} {R}{G}", true)]
    [InlineData("Plains Island Swamp Mountain", "{W}{U}{B} {R}{G}", false)]
    [InlineData("Plains Island Swamp Mountain Forest", "{W}{U}{B} {R}", false)]
    public void Coalition_Victory_wins_with_every_basic_land_type_and_every_color(string lands, string creatures, bool won)
    {
        var game = Start();
        foreach (var land in lands.Split(' ')) Tire(game, Put(game, land));
        foreach (var cost in creatures.Split(' ')) Mine(game, cost: cost);
        Foe(game);
        Put(game, "Forest", P1);
        Play(game, "Coalition Victory", "{3}{W}{U}{B}{R}{G}");
        Assert.Equal((false, won), (game.P0().Lost, game.P1().Lost));
    }

    [Theory]
    [InlineData(2, 1, Zone.Graveyard)]
    [InlineData(2, 2, Zone.Battlefield)]
    public void Unified_Will_counters_with_more_creatures_than_the_spells_controller(int mine, int theirs, Zone zone)
    {
        var game = Start();
        for (var i = 0; i < mine; i++) Mine(game);
        for (var i = 0; i < theirs; i++) Foe(game);
        Turn(game, P1);
        var ox = As(game, Body("Ox"), "{1}{G}", by: P1, settle: false);
        Play(game, "Unified Will", "{1}{U}");
        Assert.Equal(zone, In(game, ox));
    }

    [Theory]
    [InlineData("Frogmite", 4, "", 1)]
    [InlineData("Frogmite", 0, "{4}", 0)]
    [InlineData("Blaze", 0, "{3}{R}", 0)]
    public void Unravel_draws_if_less_than_the_mana_value_was_spent(string spell, int stones, string mana, int drawn)
    {
        var game = Start();
        for (var i = 0; i < stones; i++) Stone(game, P1);
        Turn(game, P1);
        var cast = As(game, spell, mana, by: P1, settle: false);
        Play(game, "Unravel", "{1}{U}{U}");
        Assert.Equal((Zone.Graveyard, drawn, 0, 20), (In(game, cast), Hand(game), Hand(game, P1), Life(game)));
    }

    [Theory]
    [InlineData("P0", 5)]
    [InlineData("P1", 3)]
    public void Invasive_Maneuvers_deals_five_if_you_control_a_spacecraft(string who, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9);
        Put(game, Thing("Ship", "{3}", "Artifact") with { Subtypes = ["Spacecraft"] }, who == "P0" ? P0 : P1);
        Play(game, "Invasive Maneuvers", "{1}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("P0", Zone.Hand)]
    [InlineData("P1", Zone.Graveyard)]
    public void View_from_Above_comes_back_if_you_control_a_white_permanent(string who, Zone zone)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Charm(game, who == "P0" ? P0 : P1);
        var it = Play(game, "View from Above", "{1}{U}");
        Assert.Equal((zone, true), (In(game, it), Has(game, mine, "Flying")));
        Turn(game, P1);
        Assert.False(Has(game, mine, "Flying"));
    }

    [Theory]
    [InlineData("P0", Zone.Graveyard)]
    [InlineData("P1", Zone.Battlefield)]
    public void Dark_Temper_destroys_instead_if_you_control_a_black_permanent(string who, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 5, 5);
        Charm(game, who == "P0" ? P0 : P1, cost: "{B}");
        Play(game, "Dark Temper", "{2}{R}");
        Assert.Equal(zone, In(game, foe));
        Assert.Equal(zone == Zone.Graveyard ? 0 : 2, game.Log.OfType<DamageDealt>().Sum(x => x.Amount));
    }

    [Theory]
    [InlineData("Stone", 3)]
    [InlineData("Darksteel Ingot", 3)]
    [InlineData("Theirs", 0)]
    public void Gleeful_Demolition_makes_three_goblins_of_an_artifact_of_yours(string at, int goblins)
    {
        var game = Start(new Do(at));
        var all = new[] { Stone(game), Put(game, "Darksteel Ingot"), Stone(game, P1, "Theirs") };
        Tire(game, all[1]);
        Play(game, "Gleeful Demolition", "{R}");
        Assert.Equal(string.Join(", ", Enumerable.Repeat("1/1 Red Creature Goblin Phyrexian", goblins)), Made(game));
        Assert.Equal((0, at == "Darksteel Ingot" ? 3 : 2), (Tokens(game, P1).Count, all.Count(x => Landed(game, x))));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Unforge_destroys_an_equipment_and_hurts_who_wore_it(bool worn, int damage)
    {
        var game = Start(new Do("Bonesplitter"));
        var (foe, mine) = (Foe(game, 1, 5), Mine(game));
        var blade = Put(game, "Bonesplitter", P1);
        if (worn) game.Emit(new Attached(blade, foe));
        Stone(game, P1);
        Play(game, "Unforge", "{2}{R}");
        Assert.Equal((Zone.Graveyard, damage, 0, "Bonesplitter"), (In(game, blade), Damage(game, foe), Damage(game, mine), Offer(game)));
    }

    [Theory]
    [InlineData(5, 2, 3)]
    [InlineData(2, 2, 0)]
    [InlineData(1, 3, 0)]
    public void Balance_of_Power_draws_up_to_the_opponents_hand(int theirs, int mine, int drawn)
    {
        var game = Start();
        for (var i = 0; i < theirs; i++) Junk(game, P1);
        for (var i = 0; i < mine; i++) Junk(game);
        Play(game, "Balance of Power", "{3}{U}{U}");
        Assert.Equal((mine + drawn, theirs), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("P0", 1)]
    [InlineData("P1", 0)]
    public void Recalibrate_draws_if_you_discarded_this_turn(string who, int drawn)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var player = who == "P0" ? P0 : P1;
        game.Discard(player, Junk(game, player));
        Play(game, "Recalibrate", "{1}{U}");
        Assert.Equal((Zone.Hand, drawn), (In(game, foe), Hand(game)));
        Turn(game, P1);
        Turn(game, P0);
        Foe(game);
        As(game, "Recalibrate", "{1}{U}");
        Assert.Equal(drawn, Hand(game));
    }

    [Theory]
    [InlineData("Crawling Chorus", 1, "3/3")]
    [InlineData("Mine", 0, "4/4")]
    public void Compleat_Devotion_draws_for_a_toxic_creature(string at, int drawn, string size)
    {
        var game = Start(new Do(at));
        var all = new[] { Put(game, "Crawling Chorus"), Mine(game) };
        Foe(game);
        Play(game, "Compleat Devotion", "{1}{W}");
        var it = all.Single(x => game.State.Object(x).Card.Name == at);
        Assert.Equal((drawn, size, "Crawling Chorus,Mine"), (Hand(game), PT(game, it), Offer(game)));
        Turn(game, P1);
        Assert.NotEqual(size, PT(game, it));
    }

    [Theory]
    [InlineData("Smuggler's Copter", "3/3 Colorless Artifact Creature Vehicle")]
    [InlineData("Stone", "Colorless Artifact")]
    public void Tune_Up_returns_an_artifact_and_a_vehicle_becomes_a_creature(string card, string looks)
    {
        var game = Start(new Do(card));
        Grave(game, Thing("Stone", "{2}", "Artifact"));
        Grave(game, "Smuggler's Copter");
        Grave(game, Thing("Theirs", "{2}", "Artifact"), P1);
        Grave(game, Trick());
        Play(game, "Tune Up", "{3}{W}");
        var it = Assert.Single(game.State.Battlefield).Id;
        Assert.Equal((looks, "Smuggler's Copter,Stone"), (Looks(game, it), Offer(game)));
        Turn(game, P1);
        Turn(game, P0);
        Assert.Equal(looks, Looks(game, it));
    }

    [Theory]
    [InlineData("Golem", 4)]
    [InlineData("Foe", 2)]
    public void Electrostatic_Bolt_deals_four_to_an_artifact_creature(string at, int damage)
    {
        var game = Start(new Do(at));
        Put(game, Golem(toughness: 9), P1);
        Foe(game, 1, 9);
        Play(game, "Electrostatic Bolt", "{R}");
        Assert.Equal((damage, damage), (game.State.Battlefield.Single(x => x.Card.Name == at).Damage, game.State.Battlefield.Sum(x => x.Damage)));
    }

    [Theory]
    [InlineData(1, 2, Zone.Graveyard)]
    [InlineData(2, 2, Zone.Graveyard)]
    [InlineData(3, 2, Zone.Battlefield)]
    public void Wretched_Banquet_destroys_a_creature_of_the_least_power(int power, int other, Zone zone)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, power);
        Mine(game, other);
        Foe(game, 5, 5, "Big");
        Play(game, "Wretched Banquet", "{B}");
        Assert.Equal(zone, In(game, foe));
    }

    [Theory]
    [InlineData("{G}{W}", "{1}{G}", Zone.Graveyard)]
    [InlineData("{R}", "{1}{G}", Zone.Battlefield)]
    [InlineData("{2}", "{2}", Zone.Battlefield)]
    public void Jaded_Response_counters_a_spell_that_shares_a_color_with_your_creature(string mine, string spell, Zone zone)
    {
        var game = Start();
        Mine(game, cost: mine);
        Foe(game);
        Charm(game, cost: "{G}");
        Turn(game, P1);
        var ox = As(game, Body("Ox", cost: spell), spell, by: P1, settle: false);
        Play(game, "Jaded Response", "{1}{U}");
        Assert.Equal(zone, In(game, ox));
    }

    [Theory]
    [InlineData(true, 2, 0)]
    [InlineData(false, 1, 1)]
    public void Chart_a_Course_discards_unless_you_attacked(bool attacked, int hand, int discarded)
    {
        var game = Start();
        if (attacked) Fight(game, [Mine(game)]);
        game.Emit(new StepBegan(Step.Main2, P0));
        Play(game, "Chart a Course", "{1}{U}");
        Assert.Equal((hand, $"2-{discarded}"), (Hand(game), Flow(game)));
    }

    [Theory]
    [InlineData("{1}{G}", "{G}", true)]
    [InlineData("{G}{W}", "{W}{G}", true)]
    [InlineData("{2}", "{3}", true)]
    [InlineData("{G}", "{R}", false)]
    [InlineData("{G}{W}", "{G}", false)]
    [InlineData("{2}", "{G}", false)]
    public void Dead_Ringers_destroys_two_creatures_of_exactly_the_same_colors(string one, string two, bool dead)
    {
        var game = Start(new Do("Foe|Other"));
        var (foe, other) = (Foe(game, cost: one), Foe(game, name: "Other", cost: two));
        var dark = Foe(game, name: "Dark", cost: "{B}{G}");
        Play(game, "Dead Ringers", "{4}{B}");
        Assert.Equal((dead ? "Graveyard,Graveyard" : "Battlefield,Battlefield", Zone.Battlefield), (Zones(game, foe, other), In(game, dark)));
        Assert.DoesNotContain("Dark", Offer(game));
    }

    [Fact]
    public void Dead_Ringers_allow_no_regeneration()
    {
        var game = Start(new Do("River Boa|Foe"));
        var (boa, foe) = (Put(game, "River Boa", P1), Foe(game));
        Use(game, boa, "regenerate", P1);
        As(game, "Dead Ringers", "{4}{B}");
        Assert.Equal("Graveyard,Graveyard", Zones(game, boa, foe));
    }

    [Theory]
    [InlineData("Green", 6)]
    [InlineData("Red", 2)]
    public void Burning_Hands_deals_six_to_a_green_creature_or_planeswalker(string at, int damage)
    {
        var game = Start(new Do(at));
        Foe(game, 1, 9, "Green");
        Foe(game, 1, 9, "Red", cost: "{R}");
        Play(game, "Burning Hands", "{1}{R}");
        Assert.Equal(damage, game.State.Battlefield.Single(x => x.Card.Name == at).Damage);
    }

    [Theory]
    [InlineData("{2}{G}", 3)]
    [InlineData("{2}{U}", 7)]
    public void Burning_Hands_burns_a_walker_by_its_color(string cost, int loyalty)
    {
        var game = Start(new Do("Walker"));
        var walker = Put(game, Thing("Walker", cost, "Planeswalker") with { Subtypes = ["Jace"] }, P1);
        game.Emit(new CountersChanged(walker, "loyalty", 9 - Counters(game, walker, "loyalty")));
        Play(game, "Burning Hands", "{1}{R}");
        Assert.Equal(loyalty, Counters(game, walker, "loyalty"));
    }

    [Theory]
    [InlineData("{W}", 4)]
    [InlineData("{U}{R}", 4)]
    [InlineData("{R}", 1)]
    public void Lightning_Dart_deals_four_to_a_white_or_blue_creature(string cost, int damage)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 9, cost: cost);
        Play(game, "Lightning Dart", "{1}{R}");
        Assert.Equal(damage, Damage(game, foe));
    }

    [Theory]
    [InlineData("{G}", 1)]
    [InlineData("{W}{B}", 1)]
    [InlineData("{R}", 2)]
    public void Gloomlance_costs_the_controller_of_a_green_or_white_creature_a_card(string cost, int hand)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, cost: cost);
        Junk(game, P1);
        Junk(game, P1);
        Junk(game);
        Play(game, "Gloomlance", "{3}{B}{B}");
        Assert.Equal((Zone.Graveyard, hand, 1), (In(game, foe), Hand(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData("Karakas", "Forest")]
    [InlineData("Plains", "Forest,Karakas")]
    public void Feast_of_Worms_costs_another_land_if_the_land_was_legendary(string at, string left)
    {
        var game = Start(new Do(at + "|Forest"), new Do("Plains|Forest"));
        foreach (var land in new[] { "Karakas", "Plains", "Forest" }) Put(game, land, P1);
        Tire(game, Put(game, "Forest"));
        Play(game, "Feast of Worms", "{3}{G}{G}");
        Assert.Equal((left, "Forest"), (Board(game, P1), Board(game)));
    }

    [Theory]
    [InlineData("Foe", "{2}{B}", Zone.Graveyard)]
    [InlineData("Stone", "{G}{W}{B}", Zone.Graveyard)]
    [InlineData("Stone", "{G}{G}{B}", Zone.Battlefield)]
    [InlineData("Stone", "{2}{B}", Zone.Battlefield)]
    public void Mythos_of_Nethroi_destroys_a_creature_or_with_GW_any_nonland_permanent(string at, string mana, Zone zone)
    {
        var game = Start(new Do(at));
        var all = new[] { Foe(game), Stone(game, P1), Put(game, "Plains", P1) };
        As(game, "Mythos of Nethroi", mana);
        Assert.Equal(zone, In(game, all[at == "Foe" ? 0 : 1]));
        Assert.Equal("Foe,Stone", Offer(game));
    }

    [Theory]
    [InlineData("Mine", 1, 1)]
    [InlineData("Theirs", 0, 1)]
    [InlineData("Token", 1, 1)]
    [InlineData("Hard", 0, 0)]
    public void Break_the_Spell_draws_for_a_permanent_of_yours_or_a_token(string at, int drawn, int gone)
    {
        var game = Start(new Do(at));
        Charm(game, name: "Mine");
        Charm(game, P1, "Theirs");
        Put(game, Thing("Token", "", "Enchantment") with { IsToken = true }, P1);
        Put(game, Thing("Hard", "{1}", "Enchantment") with { Keywords = ["Indestructible"] }, P0);
        Stone(game);
        Play(game, "Break the Spell", "{W}");
        Assert.Equal((drawn, 5 - gone), (Hand(game), game.State.Battlefield.Count()));
        Assert.Equal(gone == 0, game.State.Battlefield.Any(x => x.Card.Name == at));
        Assert.DoesNotContain("Stone", Offer(game));
    }

    [Theory]
    [InlineData(false, false, "20:20", 6)]
    [InlineData(true, false, "14:20", 0)]
    [InlineData(false, true, "20:14", 0)]
    [InlineData(true, true, "14:14", 0)]
    public void Book_Burning_mills_six_unless_someone_takes_six_damage(bool mine, bool theirs, string lives, int milled)
    {
        var game = Start(new Do("P1", yes: mine), new Do(yes: theirs));
        Play(game, "Book Burning", "{1}{R}");
        Assert.Equal((lives, milled, 1), (Lives(game), game.P1().Graveyard.Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData("Foe", Zone.Graveyard)]
    [InlineData("Other", Zone.Battlefield)]
    public void Winnow_destroys_a_permanent_with_a_namesake(string at, Zone zone)
    {
        var game = Start(new Do(at));
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Mine(game, name: "Foe");
        Grave(game, Body("Other"));
        Put(game, "Plains", P1);
        game.Emit(new ControlChanged(foe, P1));
        Play(game, "Winnow", "{1}{W}");
        Assert.Equal((zone == Zone.Graveyard ? 1 : 2, 1), (game.State.Battlefield.Count(x => x.Card.Name == "Foe"), Hand(game)));
        Assert.Equal(Zone.Battlefield, In(game, other));
        Assert.DoesNotContain("Plains", Offer(game));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Laquatuss_Disdain_counters_a_spell_cast_from_a_graveyard(bool buried)
    {
        var game = Start();
        Turn(game, P1);
        var think = buried ? Grave(game, "Think Twice", P1) : Held(game, "Think Twice", P1);
        var it = Held(game, "Laquatus's Disdain");
        As(game, think, buried ? "{2}{U}" : "{1}{U}", by: P1, settle: false);
        Assert.Equal(buried, For(game, it, "{1}{U}"));
        if (buried) As(game, it, "{1}{U}");
        else Settle(game);
        Assert.Equal((buried ? 0 : 1, buried ? Zone.Exile : Zone.Graveyard, 1), (Hand(game, P1), In(game, think), Hand(game)));
    }

    [Theory]
    [InlineData("Rod of Ruin", "{3}", true)]
    [InlineData("Prodigal Sorcerer", "", false)]
    public void Rust_counters_an_activated_ability_of_an_artifact(string source, string mana, bool offered)
    {
        var game = Start(null, new Do("P0"));
        var (rod, it) = (Put(game, source, P1), Held(game, "Rust"));
        Pay(game, rod, mana, by: P1, settle: false);
        Assert.Equal((offered, false), (For(game, it, "{G}"), For(game, it, "{U}")));
        if (offered) As(game, it, "{G}");
        else Settle(game);
        Assert.Equal((offered ? 20 : 19, Zone.Battlefield), (Life(game), In(game, rod)));
    }

    [Theory]
    [InlineData("Foe", 1, 0)]
    [InlineData("Mine", 0, 1)]
    public void Fractured_Identity_exiles_it_and_gives_each_player_but_its_controller_a_copy(string at, int mine, int theirs)
    {
        var game = Start(new Do(at));
        var all = new[] { Foe(game, 3, 4, type: "Goblin", cost: "{R}"), Mine(game, 3, 4, type: "Goblin", cost: "{R}"), Put(game, "Plains", P1) };
        var it = all[at == "Foe" ? 0 : 1];
        Count(game, it, "+1/+1", 1);
        Play(game, "Fractured Identity", "{3}{W}{U}");
        Assert.Equal((Zone.Exile, mine, theirs, "Foe,Mine"), (In(game, it), Tokens(game).Count, Tokens(game, P1).Count, Offer(game)));
        var token = Tokens(game).Concat(Tokens(game, P1)).Single();
        Assert.Equal(("3/4 Red Creature Goblin", at), (Looks(game, token.Id), token.Card.Name));
    }

    [Theory]
    [InlineData("P1", 1, 0)]
    [InlineData("P0", 0, 1)]
    public void Death_by_Dragons_gives_all_but_the_target_a_dragon(string at, int mine, int theirs)
    {
        var game = Start(new Do(at));
        Play(game, "Death by Dragons", "{4}{R}{R}");
        Assert.Equal((mine, theirs), (Tokens(game).Count, Tokens(game, P1).Count));
        var token = Tokens(game).Concat(Tokens(game, P1)).Single().Id;
        Assert.Equal(("5/5 Red Creature Dragon", "5/5 Flying"), (Looks(game, token), Is(game, token)));
    }

    [Fact]
    public void Sound_the_Call_makes_a_wolf_that_grows_with_its_namesakes_in_graveyards()
    {
        var game = Start();
        Play(game, "Sound the Call", "{2}{G}");
        Assert.Equal("2/2 Green Creature Wolf", Made(game));
        Grave(game, "Sound the Call", P1);
        Grave(game, Trick());
        Assert.Equal("3/3 Green Creature Wolf", Made(game));
        Play(game, "Sound the Call", "{2}{G}");
        Assert.Equal("4/4 Green Creature Wolf, 4/4 Green Creature Wolf", Made(game));
        foreach (var card in game.P0().Graveyard) game.MoveToZone(card, Zone.Exile);
        Assert.Equal("2/2 Green Creature Wolf, 2/2 Green Creature Wolf", Made(game));
    }

    [Theory]
    [InlineData(2, "Foe,Foe,Stone,Stone")]
    [InlineData(1, "Foe")]
    [InlineData(0, "")]
    public void Doppelgang_copies_X_permanents_X_times_each(int x, string made)
    {
        var game = Start(new Do("Foe|Stone"));
        Foe(game, 3, 4);
        Stone(game);
        Mine(game);
        As(game, "Doppelgang", $"{{{3 * x}}}{{G}}{{U}}");
        Assert.Equal((made, 0), (Names(game), Tokens(game, P1).Count));
        Assert.All(Tokens(game).Where(t => t.Card.Name == "Foe"), t => Assert.Equal("3/4 Green Creature Bear", Looks(game, t.Id)));
    }

    [Theory]
    [InlineData(5, 3, 1)]
    [InlineData(2, 3, 0)]
    [InlineData(6, 3, 2)]
    public void Dwarven_Catapult_divides_X_evenly_rounded_down(int x, int count, int damage)
    {
        var game = Start();
        var foes = Enumerable.Range(0, count).Select(_ => Foe(game, 1, 9)).ToArray();
        var mine = Mine(game);
        As(game, "Dwarven Catapult", $"{{{x}}}{{R}}");
        Assert.All(foes, f => Assert.Equal(damage, Damage(game, f)));
        Assert.Equal((0, "20:20"), (Damage(game, mine), Lives(game)));
    }

    [Theory]
    [InlineData("A|B", "Foe", 5)]
    [InlineData("A", "Foe", 2)]
    [InlineData("A|B", "C", 5)]
    public void Band_Together_has_up_to_two_of_yours_damage_another_creature(string pair, string at, int damage)
    {
        var game = Start();
        foreach (var (name, power) in new[] { ("A", 2), ("B", 3), ("C", 7) }) Mine(game, power, 9, name);
        Foe(game, 4, 9);
        var it = Held(game, "Band Together");
        Of(game).Says = (state, x) => x is not ChooseTargets ask ? null
            : ask.Candidates.Any(y => Name(state, y) == "Foe") || ask.Max == 1 && ask.Min == 1 ? DecisionResponse.Of(ask.Candidates.Where(y => Name(state, y) == at))
            : DecisionResponse.Of(ask.Candidates.Where(y => pair.Split('|').Contains(Name(state, y))).Take(ask.Max));
        Pool(game, "{1}{G}");
        Assert.False(For(game, it, "{1}{G}"));
        As(game, it, "{2}{G}");
        Assert.Equal((damage, damage), (game.State.Battlefield.Single(x => x.Card.Name == at).Damage, game.State.Battlefield.Sum(x => x.Damage)));
    }

    [Fact]
    public void Essence_Backlash_counters_a_creature_spell_and_deals_its_power_to_the_controller()
    {
        var game = Start();
        var it = Held(game, "Essence Backlash");
        Turn(game, P1);
        As(game, Thing("Gem", "{1}", "Artifact"), "{1}", by: P1, settle: false);
        Assert.False(For(game, it, "{2}{U}{R}"));
        Settle(game);
        var ox = As(game, Body("Ox", 3, 1), "{1}{G}", by: P1, settle: false);
        Play(game, "Essence Backlash", "{2}{U}{R}");
        Assert.Equal((Zone.Graveyard, "20:17"), (In(game, ox), Lives(game)));
        var tyrant = As(game, "Carnage Tyrant", "{4}{G}{G}", by: P1, settle: false);
        As(game, it, "{2}{U}{R}");
        Assert.Equal((Zone.Battlefield, "20:10"), (In(game, tyrant), Lives(game)));
    }

    [Fact]
    public void Chandras_Ignition_has_your_creature_damage_everything_else_and_the_opponent()
    {
        var game = Start(new Do("Mine"));
        var all = new[] { Mine(game, 3, 9, keywords: "Lifelink", cost: "{W}"), Mine(game, 1, 9, "Other"), Foe(game, 1, 9) };
        Play(game, "Chandra's Ignition", "{3}{R}{R}");
        Assert.Equal(("0,3,3", "29:17", "Mine,Other"), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game), Offer(game)));
    }

    [Theory]
    [InlineData("Acidic Soil", "{2}{R}", "18:17")]
    [InlineData("Price of Progress", "{1}{R}", "18:16")]
    public void Acidic_Soil_counts_lands_and_Price_of_Progress_doubles_the_nonbasic(string card, string mana, string lives)
    {
        var game = Start();
        Tire(game, Put(game, "Forest"), Put(game, "Karakas"));
        foreach (var land in new[] { "Plains", "Wasteland", "Mishra's Factory" }) Put(game, land, P1);
        Stone(game);
        Play(game, card, mana);
        Assert.Equal(lives, Lives(game));
    }

    [Fact]
    public void Kaerveks_Hex_hurts_the_nonblack_and_the_green_once_more()
    {
        var game = Start();
        var all = new[] { Foe(game, 1, 9, cost: "{R}"), Mine(game, 1, 9, cost: "{G}"), Foe(game, 1, 9, cost: "{B}{G}"), Mine(game, 1, 9, cost: "{B}") };
        Play(game, "Kaervek's Hex", "{3}{B}");
        Assert.Equal(("1,2,1,0", "20:20"), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game)));
    }

    [Fact]
    public void Sizzling_Barrage_hits_a_creature_that_blocked_this_turn()
    {
        var game = Start();
        var (mine, foe) = (Mine(game, 1, 1), Foe(game, 1, 9));
        Foe(game, name: "Idle");
        var it = Held(game, "Sizzling Barrage");
        Assert.False(For(game, it, "{1}{R}"));
        Fight(game, [mine], (foe, mine));
        game.Emit(new StepBegan(Step.Main2, P0));
        Play(game, "Sizzling Barrage", "{1}{R}");
        Assert.Equal((5, "Foe"), (Damage(game, foe), Offer(game)));
        Turn(game, P1);
        Assert.False(For(game, it, "{1}{R}"));
    }

    [Fact]
    public void Fire_and_Brimstone_burns_a_player_who_attacked_this_turn_and_you()
    {
        var game = Start();
        var it = Held(game, "Fire and Brimstone");
        var foe = Foe(game);
        Turn(game, P1);
        Assert.False(For(game, it, "{3}{W}{W}"));
        Fight(game, [foe]);
        Play(game, "Fire and Brimstone", "{3}{W}{W}");
        Assert.Equal(("14:16", "P1"), (Lives(game), Offer(game)));
    }

    [Theory]
    [InlineData("{W}", "{1}{W}", "18:18")]
    [InlineData("{G}", "{1}{W}", "20:18")]
    public void Disorder_hurts_white_creatures_and_once_each_player_who_controls_one(string mine, string theirs, string lives)
    {
        var game = Start();
        var all = new[] { Mine(game, 1, 9, cost: mine), Foe(game, 1, 9, cost: theirs), Foe(game, 1, 9, "Other", cost: "{W}{R}"), Foe(game, 1, 9, "Red", cost: "{R}") };
        Charm(game);
        Play(game, "Disorder", "{1}{R}");
        Assert.Equal((mine == "{W}" ? "2,2,2,0" : "0,2,2,0", lives), (string.Join(",", all.Select(x => Damage(game, x))), Lives(game)));
    }

    [Theory]
    [InlineData(2, "P1|Foe|Mine", "20:10", "10,0")]
    [InlineData(1, "P1|Foe|Mine", "20:15", "0,0")]
    [InlineData(2, "Foe", "20:20", "10,0")]
    public void Crackle_with_Power_deals_five_times_X_to_each_of_up_to_X_targets(int x, string at, string lives, string damage)
    {
        var game = Start(new Do(at));
        var all = new[] { Foe(game, 1, 30), Mine(game, 1, 30) };
        As(game, "Crackle with Power", $"{{{3 * x}}}{{R}}{{R}}");
        Assert.Equal((lives, damage), (Lives(game), string.Join(",", all.Select(y => Damage(game, y)))));
    }

    [Fact]
    public void Kaerveks_Hex_deals_a_green_creature_its_two_damage_at_once()
    {
        var game = Start();
        var it = Put(game, "Ripjaw Raptor");
        As(game, "Kaervek's Hex", "{3}{B}");
        Assert.Equal((2, 1), (Damage(game, it), Hand(game)));
    }

    [Fact]
    public void Seismic_Wave_deals_a_creature_it_names_twice_its_damage_at_once()
    {
        var game = Start(new Do("Ripjaw Raptor"));
        var (it, other) = (Put(game, "Ripjaw Raptor", P1), Foe(game, 1, 5));
        As(game, "Seismic Wave", "{2}{R}");
        Assert.Equal((3, 1, 1), (Damage(game, it), Damage(game, other), Hand(game, P1)));
    }

    [Theory]
    [InlineData("yes", 15)]
    [InlineData("no", 20)]
    public void Thorn_Elemental_may_go_on_though_its_blocker_has_gone(string says, int life)
    {
        var game = Start();
        var (it, foe) = (Put(game, "Thorn Elemental"), Foe(game));
        int power = Now(game, it).Power;
        Say(game, "blocked?", says);
        Declare(game, it);
        Blocks(game, (foe, it));
        game.MoveToZone(foe, Zone.Hand);
        Strike(game);
        Assert.Equal((says == "yes" ? 20 - power : life, 1), (Life(game, P1), Times(game, "blocked?")));
    }

    [Fact]
    public void Break_the_Spell_draws_though_the_permanent_goes_elsewhere()
    {
        var game = Start(new Do("Mine"));
        var mine = Charm(game, name: "Mine");
        Put(game, "Rest in Peace", P1);
        As(game, "Break the Spell", "{W}");
        Assert.Equal((Zone.Exile, 1), (In(game, mine), Hand(game)));
    }

    [Theory]
    [InlineData("Feast of Worms", "{3}{G}{G}")]
    [InlineData("Gloomlance", "{3}{B}{B}")]
    [InlineData("Unforge", "{2}{R}")]
    public void Feast_of_Worms_Gloomlance_and_Unforge_do_the_rest_to_what_is_indestructible(string card, string mana)
    {
        var game = Start(new Do("Hard"));
        Junk(game, P1);
        var land = Put(game, Named("Karakas") with { Name = "Hard", Keywords = ["Indestructible"] }, P1);
        if (card == "Gloomlance") game.MoveToZone(land, Zone.Exile);
        var bear = Foe(game, 1, 5, card == "Gloomlance" ? "Hard" : "Foe", keywords: "Indestructible");
        var blade = Put(game, Named("Bonesplitter") with { Name = card == "Unforge" ? "Hard" : "Blade", Keywords = ["Indestructible"] }, P1);
        game.Emit(new Attached(blade, bear));
        As(game, card, mana);
        Assert.Equal((card == "Gloomlance" ? Zone.Exile : Zone.Battlefield, Zone.Battlefield, Zone.Battlefield), (In(game, land), In(game, bear), In(game, blade)));
        Assert.Equal((card == "Gloomlance" ? 0 : 1, card == "Unforge" ? 2 : 0), (Hand(game, P1), Damage(game, bear)));
    }

    [Theory]
    [InlineData("A", 3)]
    [InlineData("Foe", 0)]
    [InlineData("B", 2)]
    public void Band_Together_goes_on_without_one_of_the_two_but_not_without_the_last(string gone, int damage)
    {
        var game = Start();
        foreach (var (name, power) in new[] { ("A", 2), ("B", 3) }) Mine(game, power, 9, name);
        var foe = Foe(game, 4, 9);
        Of(game).Says = (state, x) => x is not ChooseTargets ask ? null
            : DecisionResponse.Of(ask.Candidates.Where(y => Name(state, y) == "Foe" == ask.Candidates.Any(z => Name(state, z) == "Foe")).Take(ask.Max));
        As(game, "Band Together", "{2}{G}", settle: false);
        game.MoveToZone(game.State.Battlefield.Single(x => x.Card.Name == gone).Id, Zone.Hand);
        Settle(game);
        Assert.Equal((damage, damage), (gone == "Foe" ? 0 : Damage(game, foe), game.State.Battlefield.Sum(x => x.Damage)));
    }

    [Theory]
    [InlineData("Foe")]
    [InlineData("Mine")]
    public void Fractured_Identity_looks_at_the_controller_and_not_the_owner(string at)
    {
        var game = Start(new Do(at));
        var (mine, foe) = (Mine(game), Foe(game));
        game.Emit(new ControlChanged(mine, P1));
        game.Emit(new ControlChanged(foe, P0));
        As(game, "Fractured Identity", "{3}{W}{U}");
        Assert.Equal(at == "Mine" ? (1, 0) : (0, 1), (Tokens(game).Count, Tokens(game, P1).Count));
    }

    [Fact]
    public void Essence_Backlash_reads_a_power_that_an_ability_of_the_spell_defines()
    {
        var game = Start();
        Foe(game);
        Foe(game);
        Mine(game);
        Turn(game, P1);
        As(game, "Scion of the Wild", "{1}{G}{G}", by: P1, settle: false);
        As(game, "Essence Backlash", "{2}{U}{R}");
        Assert.Equal("20:18", Lives(game));
    }

    [Fact]
    public void Dwarven_Catapult_finds_no_creature_to_divide_among()
    {
        var game = Start();
        var mine = Mine(game);
        var it = As(game, "Dwarven Catapult", "{4}{R}");
        Assert.Equal((Zone.Graveyard, 0, "20:20"), (In(game, it), Damage(game, mine), Lives(game)));
    }

    [Fact]
    public void Wild_Swing_chooses_among_the_targets_that_are_left()
    {
        var gone = new HashSet<string>();
        for (var seed = 0; seed < 12; seed++)
        {
            var game = Start(new Do("Foe|Plains|Stone"));
            for (var i = 0; i < seed; i++) game.Rng.Next(3);
            var foe = Foe(game);
            Stone(game);
            Put(game, "Plains", P1);
            As(game, "Wild Swing", "{3}{R}", settle: false);
            game.MoveToZone(foe, Zone.Hand);
            Settle(game);
            gone.Add(Assert.Single(game.State.Battlefield).Card.Name);
        }
        Assert.Equal(2, gone.Count);
    }

    [Fact]
    public void Alms_Collector_reads_a_wheel()
    {
        var game = Start();
        Put(game, "Alms Collector");
        Junk(game, P1);
        As(game, "Wheel of Fortune", "{2}{R}");
        Assert.Equal((8, 1), (Hand(game), Hand(game, P1)));
    }

    [Theory]
    [InlineData("Archetype of Imagination", "Flying")]
    [InlineData("Archetype of Endurance", "Hexproof")]
    [InlineData("Archetype of Aggression", "Trample")]
    public void Archetypes_of_both_players_leave_the_keyword_to_nobody(string card, string keyword)
    {
        var game = Start();
        var all = new[] { Mine(game, keywords: keyword), Foe(game, keywords: keyword), Put(game, card), Put(game, card, P1) };
        Assert.All(all, x => Assert.False(Has(game, x, keyword)));
    }

    [Theory]
    [InlineData(false, true, 2)]
    [InlineData(false, false, 0)]
    public void Krarks_Thumb_helps_where_coins_are_flipped_until_one_is_lost(bool first, bool second, int drawn)
    {
        var game = Start(new Do(number: 1, says: "win"));
        Put(game, "Krark's Thumb");
        Coins(game, first, second);
        As(game, "Squee's Revenge", "{1}{U}{R}");
        Assert.Equal(drawn, Hand(game));
    }

    [Fact]
    public void Aven_Mindcensor_limits_an_opponents_search_of_your_library_too()
    {
        var game = Start();
        Put(game, "Aven Mindcensor");
        var mine = Deck(game, "Forest Forest Forest Ox:3 Cow:3");
        Turn(game, P1);
        As(game, "Bribery", "{3}{U}{U}", by: P1);
        Assert.Equal((Zone.Battlefield, P1, Zone.Library), (In(game, mine[3]), Whose(game, mine[3]), In(game, mine[4])));
    }

    [Fact]
    public void Outmaneuver_gets_past_a_blocker_that_has_gone()
    {
        var game = Start(new Do("Mine"));
        var (mine, other) = (Mine(game, 3, 3), Mine(game, name: "Other"));
        var (foe, second) = (Foe(game), Foe(game));
        Declare(game, mine, other);
        Blocks(game, (foe, mine), (second, other));
        As(game, "Outmaneuver", "{1}{R}");
        game.MoveToZone(foe, Zone.Hand);
        game.MoveToZone(second, Zone.Hand);
        Strike(game);
        Assert.Equal(17, Life(game, P1));
    }

    [Theory]
    [InlineData("Foe", "20:17")]
    [InlineData("Walker", "20:20")]
    public void Outmaneuver_damages_what_the_creature_attacks(string attacked, string lives)
    {
        var game = Start(new Do("Mine"));
        var (mine, foe) = (Mine(game, 3, 3), Foe(game));
        var walker = attacked == "Walker" ? Walker(game, 5, P1) : default;
        if (attacked == "Walker") Of(game).Says = (_, x) => x is ChooseAttackers ? new DecisionResponse(Attacks: [(mine, TargetRef.Of(walker))]) : null;
        Assert.Equal("Mine", Declare(game, mine));
        Assert.Equal("Foe", Blocks(game, (foe, mine)));
        As(game, "Outmaneuver", "{1}{R}");
        Strike(game);
        Assert.Equal((lives, 0), (Lives(game), Damage(game, foe)));
        if (attacked == "Walker") Assert.Equal(2, Counters(game, walker, "loyalty"));
        Assert.Equal(0, Times(game, "blocked?"));
    }

    [Fact]
    public void Rust_counters_the_ability_of_an_artifact_sacrificed_for_it()
    {
        var game = Start(null, new Do("P0"));
        var bomb = Put(game, "Pyrite Spellbomb", P1);
        Pool(game, "{R}", P1);
        game.Take(Abilities(game, bomb, P1).First(x => x.Text.Contains("damage", StringComparison.OrdinalIgnoreCase)), P1);
        Assert.Equal(Zone.Graveyard, In(game, bomb));
        As(game, "Rust", "{G}");
        Assert.Equal("20:20", Lives(game));
    }

    [Fact]
    public void Cautious_Survivor_gone_while_tapped_still_gains_life()
    {
        var game = Start();
        var it = Put(game, "Cautious Survivor");
        Tire(game, it);
        game.Emit(new StepBegan(Step.Main2, P0));
        Before(game, () => game.MoveToZone(it, Zone.Exile));
        Assert.Equal("22:20", Lives(game));
    }

    [Fact]
    public void Dosan_the_Falling_Leaf_and_City_of_Solitude_let_triggers_be()
    {
        var game = Start();
        Put(game, "City of Solitude");
        Put(game, "Dosan the Falling Leaf");
        Put(game, "Soul Warden", P1);
        As(game, Body("Ox"), "{1}{G}");
        Assert.Equal("20:21", Lives(game));
    }

    [Fact]
    public void Neriv_doubles_what_was_assigned_of_a_trampling_attacker()
    {
        var game = Start();
        Put(game, "Neriv, Heart of the Storm");
        var (it, foe) = (Mine(game, 5, 5, keywords: "Trample,Haste".Replace(',', ' ')), Foe(game, 1, 3));
        Fight(game, [it], (foe, it));
        Assert.Equal((Zone.Graveyard, 16), (In(game, foe), Life(game, P1)));
    }

    [Fact]
    public void Tainted_Remedy_reads_a_life_total_that_becomes_higher()
    {
        var game = Start();
        Put(game, "Tainted Remedy");
        Gain(game, -12, P1);
        Turn(game, P1);
        Say(game, "target", "P1", P1);
        As(game, "Blessed Wind", "{7}{W}{W}", by: P1);
        Assert.Equal("20:-4", Lives(game));
    }

    [Fact]
    public void Coalition_Victory_counts_all_types_of_a_land_and_all_colors_of_a_creature()
    {
        var game = Start();
        foreach (var land in new[] { "Savannah", "Badlands", "Island" }) Tire(game, Put(game, land));
        Mine(game, cost: "{W}{U}{B}{R}{G}");
        As(game, "Coalition Victory", "{3}{W}{U}{B}{R}{G}");
        Assert.True(game.P1().Lost);
    }

    [Fact]
    public void Omniscience_lets_a_kicker_be_paid()
    {
        var game = Start(new Do("P1"));
        Put(game, "Omniscience");
        var bolt = Held(game, "Burst Lightning");
        Pool(game, "{4}");
        game.Emit(new PriorityGiven(P0));
        game.Take(Assert.Single(game.LegalActions(P0).OfType<CastSpell>(), x => x.Card == bolt), P0);
        Settle(game);
        Assert.Equal("20:16", Lives(game));
    }

    [Fact]
    public void Metamorphic_Alteration_copies_what_the_chosen_creature_copied()
    {
        var game = Start(new Do("Foe"));
        var (mine, other, _) = (Mine(game), Mine(game, name: "Other"), Foe(game, 3, 4, type: "Goblin", cost: "{1}{R}"));
        Say(game, "target", "Mine");
        As(game, "Metamorphic Alteration", "{1}{U}");
        foreach (var x in game.State.Battlefield.Where(x => x.Controller == P1).ToList()) game.MoveToZone(x.Id, Zone.Exile);
        Of(game).Says = (state, x) => x is not ChooseTargets ask ? null : DecisionResponse.Of(ask.Candidates.Where(y => y.Object == (ask.Candidates.Any(z => z.Object == mine) && ask.Prompt.Contains("target", StringComparison.OrdinalIgnoreCase) ? other : mine)));
        As(game, "Metamorphic Alteration", "{1}{U}");
        Assert.Equal("3/4 Red Creature Goblin", Looks(game, other));
        game.MoveToZone(game.State.Battlefield.First(x => x.Card.Name == "Metamorphic Alteration").Id, Zone.Hand);
        Settle(game);
        Assert.Equal(("2/2 Green Creature Bear", "3/4 Red Creature Goblin"), (Looks(game, mine), Looks(game, other)));
    }
}
