using System.Collections.Immutable;
using MTGEngine.Agents;

namespace MTGEngine.CardTests.Parcels;

/// <summary>Plays of parcel 129: cards each with an ability that no other card has.</summary>
public sealed class Parcel129Tests : CardPlay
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

    static string Kw(Game game, ObjectId id) => string.Join(",", Now(game, id).Keywords.Where(x => !x.Contains(':') && x is not ("Emerge" or "Disguise" or "Mayhem" or "Mutate" or "Backup" or "Suspend" or "Nightbound" or "Daybound" or "Kicker" or "Devour" or "Undying" or "Melee" or "Equip" or "Ward" or "Improvise" or "Convoke" or "Delve" or "Morph" or "Megamorph" or "PartnerWith" or "Partner" or "Cycling" or "Affinity" or "Soulshift" or "MoreThanMeetsTheEye" or "Saddle" or "CumulativeUpkeep" or "Vanishing" or "Foretell" or "Firebending" or "LivingMetal" or "Crew" or "Hideaway" or "Unearth" or "Typecycling")).Order());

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


    /// <summary>From now on these of its attackers go for that planeswalker.</summary>
    static void At(Game game, ObjectId planeswalker, params ObjectId[] attackers)
    {
        foreach (var attacker in attackers) Of(game).Aims[attacker] = TargetRef.Of(planeswalker);
    }

    static string TopNames(Game game, PlayerId? of = null, int count = 3) => TopOf(game, count, of);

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

    /// <summary>Has the next rolls of a d20 come up as said.</summary>
    static void Load(Game game, int number)
    {
        while (game.Rng.Copy().Next(1, 21) != number) game.Rng.Next(1, 21);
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

    [Theory]
    [InlineData("mine", 0, 1)]
    [InlineData("mine", 1, 1)]
    [InlineData("discarded", 0, 1)]
    [InlineData("theirs", 0, 0)]
    [InlineData("token", 0, 0)]
    [InlineData("rune", 0, 0)]
    [InlineData("before", 0, 0)]
    public void Raphael_makes_a_Devil_when_a_creature_card_was_put_into_your_graveyard(string what, int active, int made)
    {
        var game = Start(new Do("P1"));
        if (what == "before") { Grave(game, Bear); Turn(game, P1); Turn(game, P0); }
        Play(game, "Raphael, Fiendish Savior", "{3}{B}{R}");
        if (active == 1) Turn(game, P1);
        if (what is "mine" or "discarded") Dies(game, what == "mine" ? Mine(game) : Held(game, Bear));
        if (what == "theirs") Dies(game, Foe(game));
        if (what == "rune") Dies(game, Held(game, Trick()));
        if (what == "token") { As(game, "Raise the Alarm", "{1}{W}"); foreach (var token in Tokens(game)) Dies(game, token.Id); }
        Begin(game, Step.End, new PlayerId(active));
        Assert.Equal(made == 1 ? "2/2 Red Creature Devil" : "", Made(game));
        if (made == 0) return;
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal("21:19", Lives(game));
    }

    [Fact]
    public void Raphael_strengthens_other_Demons_Devils_Imps_and_Tieflings_you_control()
    {
        var game = Start();
        var it = Put(game, "Raphael, Fiendish Savior");
        var kin = new[] { "Demon", "Devil", "Imp", "Tiefling", "Bear" }.Select(x => Mine(game, type: x)).ToArray();
        Assert.Equal("4/4 Flying; 3/3 Lifelink; 3/3 Lifelink; 3/3 Lifelink; 3/3 Lifelink; 2/2; 2/2", Is(game, [it, .. kin, Foe(game, type: "Devil")]));
    }

    [Theory]
    [InlineData("mine", "Foe", "2/2 Flying", "Bird")]
    [InlineData("mine", "", "6/6 Reach", "Bear")]
    [InlineData("theirs", "Foe", "6/6 Reach", "Bear")]
    [InlineData("none", "Foe", "6/6 Reach", "Bear")]
    public void Eccentric_Apprentice_makes_a_Bird_once_a_dungeon_is_completed(string who, string wants, string became, string type)
    {
        var game = Start(new Do(wants, few: wants == ""));
        var it = Play(game, "Eccentric Apprentice", "{2}{U}");
        Assert.Equal(("2/2 Flying", 1), (Is(game, it), game.P0().DungeonRoom));
        var foe = Foe(game, 5, 5, keywords: "Reach");
        Count(game, foe, "+1/+1", 1);
        if (who != "none") game.Emit(new DungeonCompleted(who == "mine" ? P0 : P1));
        Turn(game, P1, Step.BeginCombat);
        Assert.Equal("6/6 Reach", Is(game, foe));
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((became == "2/2 Flying" ? "2/2 Flying,Reach" : became, type), (Is(game, foe), string.Join(" ", Now(game, foe).Subtypes)));
        Turn(game, P1);
        Assert.Equal(("6/6 Reach", "Bear"), (Is(game, foe), string.Join(" ", Now(game, foe).Subtypes)));
    }

    [Fact]
    public void Briarbridge_Patrol_investigates_once_for_damage_to_two_creatures()
    {
        var game = Start();
        var it = Play(game, "Briarbridge Patrol", "{3}{G}");
        var (foe, other) = (Foe(game, 1, 1), Foe(game, 1, 1, "Other"));
        Fight(game, [it], (foe, it), (other, it));
        Assert.Equal(("Graveyard,Graveyard", "Colorless Artifact Clue"), (Zones(game, foe, other), Made(game)));
        Hit(game, it, P1, 1);
        Assert.Single(Tokens(game));
        Hit(game, it, Foe(game), 1);
        Assert.Equal(2, Tokens(game).Count);
        Pay(game, Tokens(game)[0].Id, "{2}");
        Assert.Equal((1, 1), (Hand(game), Tokens(game).Count));
    }

    [Theory]
    [InlineData(3, 0, true, true)]
    [InlineData(3, 1, true, true)]
    [InlineData(3, 0, false, false)]
    [InlineData(2, 0, true, false)]
    public void Briarbridge_Patrol_brings_a_creature_after_three_sacrificed_Clues(int clues, int active, bool yes, bool comes)
    {
        var game = Start(new Do("Ox", yes: yes));
        var it = Put(game, "Briarbridge Patrol");
        for (var i = 0; i < 3; i++) Hit(game, it, Foe(game), 1);
        var ox = Held(game, Creature("Ox", 7, 7, cost: "{9}"));
        if (active == 1) Turn(game, P1);
        foreach (var clue in Tokens(game).Take(clues)) Pay(game, clue.Id, "{2}");
        Begin(game, Step.End, new PlayerId(active));
        Assert.Equal(comes ? Zone.Battlefield : Zone.Hand, In(game, ox));
    }

    [Theory]
    [InlineData("itself", 2, true, 2)]
    [InlineData("mine", 2, true, 2)]
    [InlineData("mine", 2, false, 0)]
    [InlineData("mine", 0, true, 0)]
    [InlineData("theirs", 2, true, 0)]
    [InlineData("withered", 2, true, 2)]
    public void Reyhan_hands_on_the_counters_of_a_creature_that_dies(string which, int counters, bool yes, int after)
    {
        var game = Start(new Do("Heir", yes: yes));
        var it = Play(game, "Reyhan, Last of the Abzan", "{1}{B}{G}");
        Assert.Equal(("3/3", true), (PT(game, it), Has(game, it, "Partner")));
        var heir = Mine(game, name: "Heir");
        var one = which switch { "itself" => it, "theirs" => Foe(game), _ => Mine(game) };
        if (one != it) Count(game, one, "+1/+1", counters);
        else Count(game, one, "+1/+1", -1);
        if (which == "withered") Count(game, one, "-1/-1", 9);
        else Dies(game, one);
        Assert.Equal((Zone.Graveyard, after), (In(game, one), Counters(game, heir)));
    }

    [Fact]
    public void Ochre_Jelly_splits_into_halves_at_the_next_end_step()
    {
        var game = Start(new Do(number: 5));
        var it = As(game, "Ochre Jelly", "{5}{G}");
        Assert.Equal("5/5 Trample", Is(game, it));
        Dies(game, it);
        Assert.Empty(Tokens(game));
        Turn(game, P1, Step.End);
        var half = Tokens(game).Single().Id;
        Assert.Equal(("2/2 Green Creature Ooze", "Ochre Jelly"), (Looks(game, half), game.State.Object(half).Card.Name));
        Dies(game, half);
        Begin(game, Step.End, P1);
        var last = Tokens(game).Single().Id;
        Assert.Equal("1/1 Trample", Is(game, last));
        Dies(game, last);
        Turn(game, P0, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Oft_Nabbed_Goat_is_nabbed_by_opponents_and_repays_its_owner()
    {
        var game = Start();
        var it = Play(game, "Oft-Nabbed Goat", "{1}{B}");
        Assert.False(Offered(game, it, "{1}"));
        Assert.False(Offered(game, it, "{1}", by: P1));
        Turn(game, P1);
        Assert.False(Offered(game, it, "{1}"));
        Pay(game, it, "{1}", by: P1);
        Assert.Equal((P1, "-1/4", 1, 0), (Whose(game, it), PT(game, it), Hand(game, P1), Hand(game)));
        Assert.False(Offered(game, it, "{1}", by: P1));
        Turn(game, P0);
        Pay(game, it, "{1}");
        Turn(game, P1);
        Pay(game, it, "{1}", by: P1);
        Assert.Equal((P1, "-3/2", 2, 1), (Whose(game, it), PT(game, it), Hand(game, P1), Hand(game)));
        Dies(game, it);
        Assert.Equal((4, 2, "20:17"), (Hand(game), Hand(game, P1), Lives(game)));
    }

    [Fact]
    public void Oft_Nabbed_Goat_repays_nothing_without_counters()
    {
        var game = Start();
        Dies(game, Put(game, "Oft-Nabbed Goat"));
        Assert.Equal((0, "20:20"), (Hand(game), Lives(game)));
    }

    [Theory]
    [InlineData("itself", "0,2,0,1")]
    [InlineData("mine", "6,2,0,1")]
    [InlineData("plain", "5,1,0,1")]
    [InlineData("theirs", "5,1,0,1")]
    public void Slurrk_feeds_creatures_with_counters_when_one_dies(string which, string after)
    {
        var game = Start();
        var it = Play(game, "Slurrk, All-Ingesting", "{5}{G}");
        Assert.Equal(("5/5", true), (PT(game, it), Has(game, it, "Partner")));
        var (fed, bare, foe) = (Mine(game), Mine(game), Foe(game));
        Count(game, fed, "+1/+1", 1);
        Count(game, foe, "+1/+1", 1);
        var dying = which switch { "itself" => it, "theirs" => Foe(game), _ => Mine(game) };
        if (which is "mine" or "theirs") Count(game, dying, "+1/+1", 1);
        Dies(game, dying);
        Assert.Equal(after, Counted(game, "+1/+1", it, fed, bare, foe));
    }

    [Theory]
    [InlineData(0, "0/6", "3/2", 12)]
    [InlineData(1, "0/3", "3/1", 16)]
    [InlineData(-1, "0/3", "3/1", 16)]
    public void Rasaad_strikes_with_toughness_and_doubles_it_with_the_initiative(int who, string size, string other, int life)
    {
        var game = Start();
        var it = Play(game, "Rasaad yn Bashir", "{2}{W}");
        var mine = Mine(game, 3, 1);
        if (who >= 0) game.Emit(new TookInitiative(new PlayerId(who)));
        Declare(game, it, mine);
        Assert.Equal((size, other), (PT(game, it), PT(game, mine)));
        Strike(game);
        Assert.Equal(life, Life(game, P1));
        Turn(game, P1);
        Assert.Equal(("0/3", "3/1"), (PT(game, it), PT(game, mine)));
    }

    [Fact]
    public void Zurzoth_makes_a_Devil_for_the_first_card_an_opponent_draws_in_your_turn()
    {
        var game = Start(new Do("P1"));
        Play(game, "Zurzoth, Chaos Rider", "{2}{R}");
        Draws(game, 1);
        Assert.Empty(Tokens(game));
        Draws(game, 2, P1);
        Assert.Equal("1/1 Red Creature Devil", Made(game));
        Draws(game, 1, P1);
        Dies(game, Tokens(game).Single().Id);
        Assert.Equal("20:19", Lives(game));
        Turn(game, P1);
        Draws(game, 1, P1);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("Devil", false, "1-1", "1-1", 1)]
    [InlineData("Bear", false, "0-0", "0-0", 0)]
    [InlineData("Devil", true, "0-0", "0-0", 0)]
    public void Zurzoth_has_you_and_the_attacked_player_rummage_once_for_all_Devils(string type, bool walker, string mine, string theirs, int devils)
    {
        var game = Start();
        Put(game, "Zurzoth, Chaos Rider");
        var (one, two) = (Mine(game, type: type), Mine(game, type: type));
        if (walker) At(game, Put(game, "Jace Beleren", P1), one, two);
        Declare(game, one, two);
        Assert.Equal((mine, theirs, devils), (Flow(game), Flow(game, P1), Tokens(game).Count));
    }

    [Fact]
    public void The_Chain_Veil_punishes_an_end_step_without_a_loyalty_ability()
    {
        var game = Start(new Do("P1"));
        var jace = Put(game, "Jace Beleren");
        Play(game, "The Chain Veil", "{4}");
        Begin(game, Step.End);
        Assert.Equal(18, Life(game));
        Turn(game, P1, Step.End);
        Assert.Equal(18, Life(game));
        Turn(game, P0);
        Pay(game, jace, "", "each player draws");
        Dies(game, jace);
        Begin(game, Step.End);
        Assert.Equal(18, Life(game));
    }

    [Fact]
    public void The_Chain_Veil_allows_each_planeswalker_one_more_loyalty_ability_a_turn()
    {
        var game = Start(new Do("P1"));
        var (it, jace, ajani) = (Play(game, "The Chain Veil", "{4}"), Put(game, "Jace Beleren"), Put(game, "Ajani Goldmane"));
        Pay(game, jace, "", "each player draws");
        Assert.False(Offered(game, jace));
        Pay(game, it, "{4}{T}");
        Pay(game, jace, "", "target player draws");
        Assert.False(Offered(game, jace));
        Pay(game, ajani, "", "gain 2 life");
        Pay(game, ajani, "", "gain 2 life");
        Assert.False(Offered(game, ajani));
        var late = Put(game, "Chandra Nalaar");
        Pay(game, late, "", "1 damage");
        Pay(game, late, "", "1 damage");
        Assert.False(Offered(game, late));
        game.Emit(new Untapped(it));
        Pay(game, it, "{4}{T}");
        Pay(game, late, "", "1 damage");
        Assert.False(Offered(game, late));
        Turn(game, P1);
        Turn(game, P0);
        Pay(game, late, "", "1 damage");
        Assert.False(Offered(game, late));
    }

    [Theory]
    [InlineData(3, 1, 1, 1)]
    [InlineData(1, 3, 1, 1)]
    [InlineData(2, 2, 1, 0)]
    [InlineData(3, 3, 2, 1)]
    public void Sharp_Eyed_Rookie_grows_and_investigates_for_something_larger(int power, int toughness, int count, int found)
    {
        var game = Start();
        var it = Play(game, "Sharp-Eyed Rookie", "{1}{G}");
        for (var i = 0; i < count; i++) Mine(game, power, toughness);
        Settle(game);
        Assert.Equal((found == 1 ? "3/3 Vigilance" : "2/2 Vigilance", found), (Is(game, it), Tokens(game).Count));
        Foe(game, 9, 9);
        Settle(game);
        Assert.Equal(found, On(game, "Clue"));
    }

    [Theory]
    [InlineData("Divination", "{2}{U}", 15, 0, 2)]
    [InlineData("Lava Axe", "{4}{R}", 15, 2, 0)]
    [InlineData("Mind Rot", "{2}{B}", 20, 0, 0)]
    public void Spellweaver_Helix_copies_the_other_card_when_one_of_them_is_cast(string cast, string cost, int life, int mine, int theirs)
    {
        var game = Start(new Do("Divination|Lava Axe|P1"), new Do("P1"));
        Grave(game, "Divination", P1);
        Grave(game, "Lava Axe", P1);
        Play(game, "Spellweaver Helix", "{3}");
        Assert.Equal("Divination,Lava Axe", ExileOf(game, P1));
        Turn(game, P1);
        As(game, cast, cost, by: P1);
        Assert.Equal((life, mine, theirs), (Life(game, P1), Hand(game), Hand(game, P1)));
        Assert.Equal("Divination,Lava Axe", ExileOf(game, P1));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Spellweaver_Helix_needs_both_cards_of_one_graveyard_and_may_take_none(bool apart)
    {
        var game = Start(new Do("Divination|Lava Axe|P1", yes: apart));
        Grave(game, "Divination");
        Grave(game, "Lava Axe", apart ? P1 : P0);
        Play(game, "Spellweaver Helix", "{3}");
        Assert.Equal(("", ""), (ExileOf(game), ExileOf(game, P1)));
        As(game, "Lava Axe", "{4}{R}");
        Assert.Equal((15, 0), (Life(game, P1), Hand(game)));
    }

    [Theory]
    [InlineData(true, "1-1")]
    [InlineData(false, "0-0")]
    public void Retriever_Phoenix_learns_when_cast(bool cast, string flow)
    {
        var game = Start(new Do("Junk"));
        Junk(game);
        var it = cast ? Play(game, "Retriever Phoenix", "{3}{R}") : Enter(game, "Retriever Phoenix");
        Assert.Equal(("2/2 Flying,Haste", flow), (Is(game, it), Flow(game)));
    }

    [Theory]
    [InlineData(0, true, Zone.Battlefield, "0-0")]
    [InlineData(0, false, Zone.Graveyard, "0-0")]
    [InlineData(1, true, Zone.Graveyard, "0-0")]
    public void Retriever_Phoenix_returns_from_the_graveyard_instead_of_learning(int learner, bool yes, Zone zone, string flow)
    {
        var game = Start(new Do("Junk", yes: yes), new Do("Junk"));
        Junk(game);
        Junk(game, P1);
        var it = Grave(game, "Retriever Phoenix");
        Enter(game, "Professor of Symbology", new PlayerId(learner));
        Assert.Equal((zone, flow, learner == 1 ? "1-1" : "0-0"), (In(game, it), Flow(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData("Flying|Flying Reach|Vigilance FirstStrike", 4)]
    [InlineData("DoubleStrike|Deathtouch|Haste Hexproof Indestructible|Lifelink Menace", 7)]
    [InlineData("Defender|Flash", 0)]
    public void Odric_counts_the_abilities_found_among_your_creatures(string found, int blood)
    {
        var game = Start();
        foreach (var keywords in found.Split('|')) Mine(game, keywords: keywords);
        Foe(game, keywords: "Trample");
        Play(game, "Odric, Blood-Cursed", "{1}{R}{W}");
        Assert.Equal(blood, On(game, "Blood"));
        Assert.Equal(blood, Tokens(game).Count);
    }

    [Fact]
    public void Odric_counts_hexproof_from_a_color_as_hexproof()
    {
        var game = Start();
        Put(game, "Knight of Grace");
        Enter(game, "Odric, Blood-Cursed");
        Assert.Equal(2, On(game, "Blood"));
    }

    [Theory]
    [InlineData("P1", 2)]
    [InlineData("P0", 1)]
    public void Wreck_Hunter_makes_Powerstones_for_the_nonland_cards_wrecked_this_turn(string whose, int stones)
    {
        var game = Start(new Do(whose));
        Dies(game, Foe(game));
        Turn(game, P1);
        Dies(game, Foe(game));
        Dies(game, Stone(game, P1));
        Dies(game, Put(game, "Plains", P1));
        Dies(game, Mine(game));
        Dies(game, Held(game, Bear, P1));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        foreach (var token in Tokens(game, P1)) Dies(game, token.Id);
        var it = Held(game, "Wreck Hunter");
        foreach (var less in TooLittle("{B}{B}")) Assert.False(Castable(game, it, less));
        As(game, it, "{B}{B}");
        Assert.Equal((stones, 0), (On(game, "Powerstone"), Tokens(game, P1).Count));
        var stone = Tokens(game)[0].Id;
        Assert.Equal((true, "Colorless Artifact Powerstone", "C"), (Tapped(game, stone), Looks(game, stone), TapsFor(game, stone)));
    }

    [Fact]
    public void Rite_of_the_Raging_Storm_gives_each_player_an_Elemental_that_spares_you()
    {
        var game = Start();
        Play(game, "Rite of the Raging Storm", "{3}{R}{R}");
        var jace = Put(game, "Jace Beleren");
        Turn(game, P1, Step.Upkeep);
        var theirs = Tokens(game, P1).Single();
        Assert.Equal(("5/1 Red Creature Elemental", "5/1 Haste,Trample", "Lightning Rager", 0), (Looks(game, theirs.Id), Is(game, theirs.Id), theirs.Card.Name, Tokens(game).Count));
        var foe = Foe(game);
        Assert.Equal("Foe", Declare(game, theirs.Id, foe));
        Strike(game);
        Assert.Equal((18, 3), (Life(game), Counters(game, jace, "loyalty")));
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game, P1));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal("Lightning Rager", Declare(game, Tokens(game).Single().Id));
        Strike(game);
        Assert.Equal(15, Life(game, P1));
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
    }

    [Fact]
    public void Thran_Spider_gives_both_players_a_tapped_Powerstone_and_digs_for_artifacts()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Thran Spider", "{3}");
        Assert.Equal("2/4 Reach", Is(game, it));
        foreach (var who in new[] { P0, P1 })
            Assert.Equal(("Colorless Artifact Powerstone", true), (Made(game, who), Tokens(game, who).Single().Tapped));
        Deck(game, "Ox:1 Rune:1:Instant Relic:3:Artifact Elk:1 Gem:3:Artifact");
        Say(game, "", "Relic|Ox");
        Pay(game, it, "{7}");
        Assert.Equal(("Relic", "Gem", "Elk,Ox,Rune"), (HandOf(game), TopOf(game, 1), Bottoms(game, 3)));
    }

    [Fact]
    public void Preston_Garvey_settles_lands_and_untaps_what_is_enchanted()
    {
        var game = Start(new Do("Swamp|Island"));
        var it = Play(game, "Preston Garvey, Minuteman", "{2}{R}{G}{W}");
        var (swamp, island, mine, bare) = (Put(game, "Swamp"), Put(game, "Island"), Mine(game), Mine(game, name: "Bare"));
        Put(game, "Plains", P1);
        Turn(game, P1, Step.BeginCombat);
        Assert.Empty(Tokens(game));
        Turn(game, P0, Step.BeginCombat);
        var aura = Tokens(game).Single();
        Assert.Equal(("Green Enchantment Aura", "Settlement", swamp, "Island,Swamp"), (Looks(game, aura.Id), aura.Card.Name, aura.AttachedTo, Offer(game)));
        Assert.Equal(("BGRUW", "U"), (TapsFor(game, swamp), TapsFor(game, island)));
        Wear(game, "Unholy Strength", mine);
        Tire(game, swamp, island, mine, bare);
        Combat(game, Step.DeclareAttackers, [it]);
        Assert.Equal("UTUT", Turned(game, swamp, island, mine, bare));
    }

    [Theory]
    [InlineData("Foe", true)]
    [InlineData("Mine", false)]
    public void The_Rani_marks_and_goads_another_creature(string wants, bool theirs)
    {
        var game = Start(new Do(wants));
        var (mine, foe) = (Mine(game), Foe(game));
        var it = Play(game, "The Rani", "{1}{U}{B}{R}");
        var aura = Tokens(game).Single();
        var marked = theirs ? foe : mine;
        Assert.Equal(("Red Enchantment Aura", "mark of the rani", marked, "Foe,Mine"), (Looks(game, aura.Id), aura.Card.Name.ToLowerInvariant(), aura.AttachedTo, Offer(game)));
        Assert.Equal("4/4", PT(game, marked));
        Declare(game, it, mine);
        Assert.Equal((2, "6/6"), (Tokens(game).Count, PT(game, marked)));
        Strike(game);
        Assert.Equal(theirs ? 0 : 1, On(game, "Clue"));
        Turn(game, P1);
        Assert.Equal(theirs ? "Foe" : "", AttacksUnbidden(game));
        if (theirs) Strike(game);
        Assert.Equal((theirs ? 14 : 20, theirs ? 0 : 1), (Life(game), On(game, "Clue")));
    }

    [Fact]
    public void Selenia_doubles_the_life_you_gain_and_curses_an_opponent_to_lose_double()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Selenia, the Cursed Heart", "{4}{W}{B}");
        Assert.Equal("2/5 Flying,Lifelink", Is(game, it));
        Gain(game, 3);
        Gain(game, 3, P1);
        Hit(game, it, P1, 2);
        Assert.Equal("30:21", Lives(game));
        Dies(game, it);
        var curse = Tokens(game).Single();
        Assert.Equal(("Black Enchantment Aura Curse", "Selenia's Curse", true), (Looks(game, curse.Id), curse.Card.Name, Now(game, curse.Id).Supertypes.Contains("Legendary")));
        Gain(game, -3, P1);
        Gain(game, -3);
        Assert.Equal("27:15", Lives(game));
        As(game, "Shock", "{R}");
        Assert.Equal("27:11", Lives(game));
        Gain(game, 3);
        Assert.Equal("30:11", Lives(game));
    }

    [Fact]
    public void Kestia_draws_for_each_attacker_that_is_enchanted_or_an_enchantment()
    {
        var game = Start();
        var it = Play(game, "Kestia, the Cultivator", "{1}{G}{W}{U}");
        var (worn, bare, home) = (Mine(game), Mine(game), Mine(game));
        Wear(game, "Unholy Strength", worn);
        Wear(game, "Unholy Strength", home);
        Wear(game, "Unholy Strength", it);
        Declare(game, it, worn, bare);
        Assert.Equal("2-0", Flow(game));
        Strike(game);
        var foe = Foe(game);
        Wear(game, "Unholy Strength", foe);
        Turn(game, P1);
        Declare(game, foe);
        Assert.Equal("2-0", Flow(game));
    }

    [Fact]
    public void Kestia_bestowed_strengthens_a_creature_and_draws_as_it_attacks()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        var it = Way(game, "Kestia, the Cultivator", "{3}{G}{W}{U}", "with bestow");
        Assert.Equal(("6/6", mine, false), (PT(game, mine), game.State.Object(it).AttachedTo, Now(game, it).IsCreature));
        Declare(game, mine);
        Assert.Equal("1-0", Flow(game));
        Dies(game, mine);
        Assert.Equal(("4/4", Zone.Battlefield), (PT(game, it), In(game, it)));
    }

    [Theory]
    [InlineData(Zone.Library)]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Kassandra_finds_the_Spear_of_Leonidas_wherever_it_is(Zone zone)
    {
        var game = Start(new Do("The Spear of Leonidas"));
        var spear = Put(game, "The Spear of Leonidas", P0, zone);
        Put(game, "Shadowspear", P0, zone);
        var it = Play(game, "Kassandra, Eagle Bearer", "{1}{R}{W}");
        Assert.Equal(("2/2 Haste", Zone.Battlefield, 0), (Is(game, it), In(game, spear), On(game, "Shadowspear")));
        Assert.True(Shuffles(game) > 0);
    }

    [Theory]
    [InlineData("Shadowspear", "1-0")]
    [InlineData("Bonesplitter", "0-0")]
    [InlineData("", "0-0")]
    public void Kassandra_draws_when_a_creature_with_a_legendary_Equipment_hits(string equipment, string flow)
    {
        var game = Start();
        Put(game, "Kassandra, Eagle Bearer");
        var (mine, other) = (Mine(game), Mine(game));
        if (equipment != "") Wear(game, equipment, mine);
        Hit(game, mine, P1, 1, false);
        Assert.Equal("0-0", Flow(game));
        Declare(game, mine, other);
        Strike(game);
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void Way_of_the_Mind_Sculptor_makes_a_Jace_and_draws_for_two_loyalty_spent()
    {
        var game = Start();
        Play(game, "Way of the Mind Sculptor", "{4}{U}");
        var jace = Tokens(game).Single().Id;
        Assert.Equal(("Blue Planeswalker Jace", 5), (Looks(game, jace), Counters(game, jace, "loyalty")));
        Pay(game, jace, "", "surveil 1");
        Assert.Equal((4, "0-0", "1"), (Counters(game, jace, "loyalty"), Flow(game), Scried(game, surveil: true)));
        Turn(game, P0);
        Pay(game, jace, "", "draw a card", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((1, "1-0", jace), (Counters(game, jace, "loyalty"), Flow(game), game.State.Stack.Single().Source));
        Settle(game);
        Assert.Equal("2-0", Flow(game));
    }

    [Theory]
    [InlineData(1, "0-0")]
    [InlineData(2, "1-0")]
    public void Way_of_the_Mind_Sculptor_counts_the_loyalty_of_an_X(int x, string flow)
    {
        var game = Start(new Do("Foe", number: x));
        Put(game, "Way of the Mind Sculptor");
        var chandra = Put(game, "Chandra Nalaar");
        var foe = Foe(game, 9, 9);
        Use(game, chandra, "X damage");
        Assert.Equal((x, 6 - x, flow), (Damage(game, foe), Counters(game, chandra, "loyalty"), Flow(game)));
        Turn(game, P0);
        Use(game, chandra, "1 damage");
        Assert.Equal(flow, Flow(game));
    }

    [Fact]
    public void The_Foretold_Soldier_is_foretold_again_by_the_damage_it_deals()
    {
        var game = Start();
        var it = Held(game, "The Foretold Soldier");
        As(game, it, "{2}", "foretell");
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, it, "{1}{U}"));
        As(game, it, "{1}{G}", "foretold");
        Turn(game, P0);
        var (foe, other) = (Foe(game), Foe(game, name: "Other"));
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game, (foe, it), (other, it)));
        Strike(game);
        Assert.Equal((Zone.Graveyard, Zone.Exile, true), (In(game, foe), In(game, it), FaceDown(game, it)));
        Assert.False(For(game, it, "{2}{G}{G}"));
        Turn(game, P1);
        Turn(game, P0);
        As(game, it, "{1}{G}", "foretold");
        Assert.Equal("6/6", PT(game, it));
    }

    [Fact]
    public void The_Foretold_Soldier_must_be_blocked_and_leaves_for_noncombat_damage_too()
    {
        var game = Start();
        var it = Play(game, "The Foretold Soldier", "{2}{G}{G}");
        Foe(game);
        Declare(game, it);
        Assert.Equal("Foe", Blocks(game));
        Hit(game, it, P1, 1);
        Assert.Equal((Zone.Exile, true), (In(game, it), FaceDown(game, it)));
    }

    [Theory]
    [InlineData(false, "Ox")]
    [InlineData(true, "Elk,Ox")]
    public void Neriv_exiles_a_card_for_each_differently_named_token(bool soldiers, string exiled)
    {
        var game = Start();
        var it = Play(game, "Neriv, Crackling Vanguard", "{2}{R}{W}{B}");
        Assert.Equal(("4/4 Deathtouch,Flying", "1/1 Red Creature Goblin, 1/1 Red Creature Goblin"), (Is(game, it), Made(game)));
        if (soldiers) As(game, "Raise the Alarm", "{1}{W}");
        Stone(game);
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        var cards = Deck(game, "Ox:1 Elk:1 Cat:1 Dog:1");
        Declare(game, it);
        Assert.Equal(exiled, ExileOf(game));
        Assert.False(CanCast(game, cards[0]));
    }

    [Fact]
    public void Ulamog_the_Defiler_exiles_half_a_library_and_is_as_large_as_the_dearest_card_in_exile()
    {
        var game = Start(new Do("P1"));
        Thin(game, 3, P1);
        Deck(game, "Ox:2 Elk:6 Cat:1 Dog:9", P1);
        var it = Play(game, "Ulamog, the Defiler", "{10}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        Assert.Equal((3, 1), (Library(game, P1), game.State.Stack.Count));
        Settle(game);
        Assert.Equal(("16/16", 9), (PT(game, it), Counters(game, it)));
        for (var i = 0; i < 10; i++) Put(game, "Plains", P1);
        game.Emit(new SummoningSicknessCleared(P0));
        Count(game, it, "+1/+1", -7);
        Declare(game, it);
        Assert.Equal(8, On(game, "Plains", P1));
    }

    [Theory]
    [InlineData(2, Zone.Graveyard, 0)]
    [InlineData(1, Zone.Battlefield, 1)]
    public void Ulamog_the_Defiler_is_warded_by_two_permanents(int stones, Zone zone, int left)
    {
        var game = Start(null, new Do("Ulamog, the Defiler"));
        var it = Put(game, "Ulamog, the Defiler");
        Count(game, it, "+1/+1", 1);
        for (var i = 0; i < stones; i++) Stone(game, P1);
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal((zone, left), (In(game, it), On(game, "Stone", P1)));
    }

    [Fact]
    public void Skyclave_Apparition_exiles_a_cheap_permanent_and_leaves_its_owner_an_Illusion()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 9, 9, cost: "{4}");
        Foe(game, name: "Dear", cost: "{5}");
        Put(game, "Plains", P1);
        Stone(game);
        Stone(game, P1, "Rock");
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        var it = Play(game, "Skyclave Apparition", "{1}{W}{W}");
        Assert.Equal(("Foe,Rock", Zone.Exile, 2), (Offer(game), In(game, foe), Tokens(game, P1).Count));
        Dies(game, it);
        Assert.Equal((Zone.Exile, "1/1 White Creature Soldier, 1/1 White Creature Soldier, 4/4 Blue Creature Illusion", ""), (In(game, foe), Made(game, P1), Made(game)));
    }

    [Fact]
    public void Skyclave_Apparition_gives_the_owner_the_Illusion_and_nobody_one_for_nothing()
    {
        var game = Start(new Do("Ox"));
        var ox = Mine(game, name: "Ox", cost: "{3}");
        game.Emit(new ControlChanged(ox, P1));
        var it = Enter(game, "Skyclave Apparition");
        Dies(game, it);
        Assert.Equal((Zone.Exile, "3/3 Blue Creature Illusion", ""), (In(game, ox), Made(game), Made(game, P1)));
        Dies(game, Enter(game, "Skyclave Apparition"));
        Assert.Single(Tokens(game));
    }

    [Fact]
    public void Tangle_Wire_taps_fewer_of_each_players_permanents_every_turn()
    {
        var game = Start();
        var it = Play(game, "Tangle Wire", "{3}");
        Assert.Equal(4, Counters(game, it, "fade"));
        ObjectId[] theirs = [Foe(game), Stone(game, P1), Put(game, "Plains", P1), Put(game, "Plains", P1), Put(game, "Plains", P1), Charm(game, P1)];
        Mine(game);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal((4, false, false), (theirs.Count(x => Tapped(game, x)), Tapped(game, theirs[5]), Tapped(game, it)));
        foreach (var id in theirs) game.Emit(new Untapped(id));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((3, 2, 0), (Counters(game, it, "fade"), game.State.Battlefield.Count(x => x.Tapped && x.Controller == P0), theirs.Count(x => Tapped(game, x))));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(3, theirs.Count(x => Tapped(game, x)));
        foreach (var left in new[] { 2, 1, 0 })
        {
            Turn(game, P0, Step.Upkeep);
            Assert.Equal(left, Counters(game, it, "fade"));
        }
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Teysa_investigates_if_an_opponent_lost_life_and_raises_one_Spirit_a_turn()
    {
        var game = Start();
        var it = Play(game, "Teysa, Opulent Oligarch", "{1}{W}{B}");
        Assert.True(Has(game, it, "Deathtouch"));
        Gain(game, -2);
        Begin(game, Step.End);
        Assert.Empty(Tokens(game));
        Turn(game, P1);
        Gain(game, -2, P1);
        Begin(game, Step.End, P1);
        Assert.Empty(Tokens(game));
        foreach (var clues in new[] { 1, 2 })
        {
            Turn(game, P0);
            Gain(game, -1, P1);
            Gain(game, 5, P1);
            Gain(game, -1, P1);
            Begin(game, Step.End);
            Assert.Equal(clues, On(game, "Clue"));
        }
        foreach (var clue in Tokens(game)) Pay(game, clue.Id, "{2}");
        Assert.Equal(("1/1 White Black Creature Spirit", 2), (Made(game), Hand(game)));
        Assert.True(Has(game, Tokens(game).Single().Id, "Flying"));
    }

    [Theory]
    [InlineData(true, "5/2", "2")]
    [InlineData(false, "2/2", "")]
    public void Guardian_of_New_Benalia_scries_when_it_enlists(bool yes, string size, string scried)
    {
        var game = Start(new Do("Mine|Junk", yes: yes));
        var mine = Mine(game, 3, 3);
        var it = Play(game, "Guardian of New Benalia", "{1}{W}");
        Declare(game, it);
        Assert.Equal((size, yes, scried), (PT(game, it), Tapped(game, mine), Scried(game)));
        Strike(game);
        Assert.False(Offered(game, it));
        var junk = Junk(game);
        game.Emit(new Untapped(it));
        Pay(game, it);
        Assert.Equal((Zone.Graveyard, true, true), (In(game, junk), Has(game, it, "Indestructible"), Tapped(game, it)));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Theory]
    [InlineData("Foe", false)]
    [InlineData("Foe", true)]
    [InlineData("Mine", false)]
    public void Turn_Inside_Out_manifests_dread_if_its_target_dies_this_turn(string wants, bool later)
    {
        var game = Start(new Do(wants + "|Ox"));
        var target = wants == "Foe" ? Foe(game) : Mine(game);
        Deck(game, "Ox:3 Elk:3 Cat:3");
        As(game, "Turn Inside Out", "{R}");
        Assert.Equal("5/2", PT(game, target));
        if (later) Turn(game, P1);
        Dies(game, target);
        if (later)
        {
            Assert.Equal((0, "Ox"), (game.State.Battlefield.Count(), TopOf(game, 1)));
            return;
        }
        var made = game.State.Battlefield.Single();
        Assert.Equal((P0, true, "2/2", "Cat"), (made.Controller, made.FaceDown, PT(game, made.Id), TopOf(game, 1)));
        Assert.Equal(1, game.P0().Graveyard.Count(x => game.State.Object(x).Card.Name is "Ox" or "Elk"));
        TurnUp(game, made.Id, "{3}");
        Assert.False(FaceDown(game, made.Id));
    }

    [Theory]
    [InlineData("Forest", "2/2", "Forest", "Elk")]
    [InlineData("Ox:3", "3/3", "", "Ox")]
    public void Subterranean_Schooner_sends_a_creature_that_crewed_it_exploring(string top, string size, string hand, string left)
    {
        var game = Start(new Do("Crew|Other"));
        var it = Play(game, "Subterranean Schooner", "{1}{U}");
        var crew = Mine(game, name: "Crew");
        var other = Mine(game, name: "Other");
        Say(game, "crew", "Crew");
        Pay(game, it, "", "crew");
        Assert.Equal("3/4 Blue Artifact Creature Vehicle", Looks(game, it));
        Deck(game, top + " Elk:1");
        Say(game, "graveyard", "no");
        Declare(game, it);
        Assert.Equal(("TU", "Crew", hand, size, "2/2", left), (Turned(game, crew, other), Offer(game), HandOf(game), PT(game, crew), PT(game, other), TopOf(game, 1)));
    }

    [Fact]
    public void Nuka_Nuke_Launcher_irradiates_the_defender_for_each_spell_until_the_end_of_their_next_turn()
    {
        var game = Start(new Do("Mine"));
        var it = Play(game, "Nuka-Nuke Launcher", "{2}");
        var mine = Mine(game, cost: "{B}");
        Pay(game, it, "{3}", "equip");
        Assert.Equal("5/2", PT(game, mine));
        Spell(game, "{1}", by: P1);
        Assert.Equal(0, game.P1().CountersOf("rad"));
        Declare(game, mine);
        var (green, black, golem) = (Foe(game), Foe(game, name: "Shade", cost: "{B}"), Put(game, Golem(), P1));
        Assert.Equal("Shade,Golem", Blocks(game, (green, mine), (black, mine), (golem, mine)));
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}");
        Assert.Equal((0, 2), (game.P0().CountersOf("rad"), game.P1().CountersOf("rad")));
        Turn(game, P1);
        Spell(game, "{1}", by: P1);
        Spell(game, "{1}", by: P1);
        Assert.Equal(6, game.P1().CountersOf("rad"));
        Turn(game, P0);
        Spell(game, "{1}", by: P1);
        Assert.Equal(6, game.P1().CountersOf("rad"));
    }

    [Fact]
    public void Xanathar_silences_an_opponent_and_plays_from_the_top_of_their_library()
    {
        var game = Start(new Do("P1"));
        Play(game, "Xanathar, Guild Kingpin", "{4}{U}{B}");
        var shock = Held(game, "Shock", P1);
        var hand = Held(game, Creature("Own", cost: "{R}"));
        Top(game, "Plains", P1);
        var land = Top(game, "Mountain", P1);
        var (elk, ox) = (Top(game, Creature("Elk", cost: "{1}{G}"), P1), Top(game, Creature("Ox", cost: "{R}"), P1));
        Assert.False(For(game, ox, "{R}"));
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.False(For(game, shock, "{R}", by: P1));
        Assert.False(For(game, elk, "{1}{G}"));
        Assert.False(For(game, hand, "{U}"));
        As(game, ox, "{U}");
        As(game, elk, "{U}{U}");
        Assert.Equal((P0, P0), (Whose(game, ox), Whose(game, elk)));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        Assert.Equal((Zone.Battlefield, P0), (In(game, land), Whose(game, land)));
        Assert.DoesNotContain(game.LegalActions(P0), x => x is PlayLand);
        var late = Top(game, Creature("Late", cost: "{R}"), P1);
        Assert.True(For(game, late, "{U}"));
        Turn(game, P1);
        Assert.True(For(game, shock, "{R}", by: P1));
        Turn(game, P0);
        Assert.False(For(game, late, "{U}"));
    }

    [Theory]
    [InlineData(false, true, "5/5")]
    [InlineData(true, true, "8/8")]
    [InlineData(false, false, "2/2")]
    public void Unruly_Krasis_lends_its_power_as_base_size(bool adapted, bool yes, string size)
    {
        var game = Start(new Do("Mine", yes: yes));
        var it = Play(game, "Unruly Krasis", "{1}{G}{U}");
        if (adapted)
        {
            Pay(game, it, "{3}{G}{U}");
            Pay(game, it, "{3}{G}{U}");
        }
        Assert.Equal(adapted ? "7/7 Trample" : "4/4 Trample", Is(game, it));
        var mine = Mine(game, 1, 1);
        Foe(game);
        Count(game, mine, "+1/+1", 1);
        Declare(game, it);
        Count(game, it, "+1/+1", 1);
        Assert.Equal(("Mine", size), (Offer(game), PT(game, mine)));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Theory]
    [InlineData("mine", 3)]
    [InlineData("itself", 3)]
    [InlineData("bare", 0)]
    [InlineData("token", 0)]
    [InlineData("theirs", 0)]
    public void Felisa_makes_an_Inkling_for_each_counter_of_a_creature_that_dies(string which, int made)
    {
        var game = Start();
        var it = Play(game, "Felisa, Fang of Silverquill", "{2}{W}{B}");
        if (which == "token") As(game, "Raise the Alarm", "{1}{W}");
        var one = which switch { "itself" => it, "token" => Tokens(game)[0].Id, "theirs" => Foe(game), _ => Mine(game) };
        if (which != "bare")
        {
            Count(game, one, "+1/+1", 2);
            Count(game, one, "oil", 1);
        }
        Dies(game, one);
        var inklings = Tokens(game).Where(x => x.Card.Subtypes.Contains("Inkling")).ToList();
        Assert.Equal(made, inklings.Count);
        Assert.All(inklings, x => Assert.Equal(("2/1 White Black Creature Inkling", true, true), (Looks(game, x.Id), x.Tapped, Has(game, x.Id, "Flying"))));
    }

    [Fact]
    public void Felisa_mentors_a_weaker_attacker()
    {
        var game = Start(new Do("Mine"));
        var (it, mine) = (Put(game, "Felisa, Fang of Silverquill"), Mine(game));
        Declare(game, it, mine);
        Assert.Equal(("3/2 Flying,Mentor", "3/3"), (Is(game, it), PT(game, mine)));
    }

    [Theory]
    [InlineData(2, 1, true, "3-0", "17:16")]
    [InlineData(2, 1, false, "0-0", "20:16")]
    [InlineData(0, 0, true, "0-0", "20:18")]
    public void Bebop_may_draw_and_lose_life_for_each_counter_on_him(int plus, int oil, bool yes, string flow, string lives)
    {
        var game = Start(new Do("P0|Rocksteady, Mutant Marauder"));
        var partner = Put(game, "Rocksteady, Mutant Marauder", P0, Zone.Library);
        var it = Play(game, "Bebop, Skull & Crossbones", "{1}{B}");
        Assert.Equal(("2/1 Deathtouch", Zone.Hand), (Is(game, it), In(game, partner)));
        Count(game, it, "+1/+1", plus);
        Count(game, it, "oil", oil);
        if (!yes) Say(game, "", "no");
        Declare(game, it);
        Strike(game);
        Assert.Equal((flow, lives), (Flow(game), Lives(game)));
    }

    [Fact]
    public void Niv_Mizzet_Guildpact_counts_different_color_pairs_among_your_permanents()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Niv-Mizzet, Guildpact", "{W}{U}{B}{R}{G}");
        foreach (var cost in new[] { "{W}{U}", "{U}{W}", "{B}{G}", "{R}", "{U}{B}{R}", "{3}" }) Charm(game, cost: cost);
        Charm(game, P1, cost: "{R}{W}");
        Assert.Equal("6/6 Flying", Is(game, it).Replace(",HexproofFromMulticolored", ""));
        Assert.False(For(game, Held(game, "Terminate", P1), "{B}{R}", by: P1));
        Assert.True(For(game, Held(game, "Murder", P1), "{1}{B}{B}", by: P1));
        Declare(game, it);
        Strike(game);
        Assert.Equal(("22:12", "2-0"), (Lives(game), Flow(game, P1)));
    }

    [Theory]
    [InlineData(false, "2/3", "One,Zero")]
    [InlineData(true, "1/2", "Zero")]
    public void Custodi_Soulcaller_returns_what_costs_no_more_than_the_players_attacked(bool walker, string size, string offered)
    {
        var game = Start(new Do("One|Zero"));
        var it = Play(game, "Custodi Soulcaller", "{1}{W}{W}");
        var jace = Put(game, "Jace Beleren", P1);
        var one = Grave(game, Creature("One", cost: "{W}"));
        var zero = Grave(game, Creature("Zero", cost: "{0}"));
        Grave(game, Creature("Two", cost: "{2}"));
        Grave(game, Trick("{W}"));
        if (walker) At(game, jace, it);
        Declare(game, it);
        Assert.Equal((size, offered), (PT(game, it), Offer(game)));
        Assert.Equal(walker ? "Graveyard,Battlefield" : "Battlefield,Graveyard", Zones(game, one, zero));
    }

    [Fact]
    public void Netherborn_Phalanx_drains_for_each_creature_of_an_opponent_and_transmutes()
    {
        var game = Start(new Do("Ox"));
        Mine(game);
        Foe(game);
        Foe(game);
        Stone(game, P1);
        Play(game, "Netherborn Phalanx", "{5}{B}");
        Assert.Equal("20:18", Lives(game));
        var second = Held(game, "Netherborn Phalanx");
        var (ox, elk) = (Top(game, Creature("Ox", cost: "{4}{G}{G}")), Top(game, Creature("Elk", cost: "{5}")));
        OnlyAsASorcery(game, second, "{1}{B}{B}");
        Pay(game, second, "{1}{B}{B}");
        Assert.Equal("Graveyard,Hand,Library", Zones(game, second, ox, elk));
    }

    [Fact]
    public void Blade_of_Shared_Souls_makes_its_bearer_a_copy_while_attached()
    {
        var game = Start(new Do("Ox|Mine"));
        var (ox, mine) = (Mine(game, 5, 6, "Ox", "Ox", "{4}{W}"), Mine(game));
        Foe(game);
        var it = Play(game, "Blade of Shared Souls", "{2}{U}");
        var rebel = Tokens(game).Single().Id;
        Assert.Equal(("5/6 White Creature Ox", "Mine,Ox"), (Looks(game, rebel), Offer(game)));
        Dies(game, ox);
        Assert.Equal("5/6", PT(game, rebel));
        Say(game, "", "Test Elk|Mine");
        Put(game, Creature("Test Elk", 1, 7, "Elk", "{U}"), P0);
        Of(game).Picks.Clear();
        Then(game, "Mine", "Test Elk");
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("2/2 Red Creature Rebel", "1/7 Blue Creature Elk"), (Looks(game, rebel), Looks(game, mine)));
        Dies(game, it);
        Assert.Equal("2/2 Green Creature Bear", Looks(game, mine));
    }

    [Fact]
    public void Blade_of_Shared_Souls_may_leave_its_bearer_as_it_is()
    {
        var game = Start(new Do("Ox", yes: false));
        Mine(game, 5, 6, "Ox");
        Play(game, "Blade of Shared Souls", "{2}{U}");
        Assert.Equal("2/2 Red Creature Rebel", Made(game));
    }

    [Theory]
    [InlineData(0, "Ore,Relic", Zone.Hand)]
    [InlineData(1, "Gem,Ore,Relic", Zone.Battlefield)]
    public void Covert_Technician_smuggles_in_an_artifact_as_dear_as_the_damage(int grown, string offered, Zone gem)
    {
        var game = Start(new Do("Gem|Relic"));
        var scout = Mine(game, 1, 1, "Scout");
        var it = Held(game, "Covert Technician");
        Assert.False(Offered(game, it, "{1}{U}"));
        Declare(game, scout);
        Blocks(game);
        Pay(game, it, "{1}{U}");
        Assert.Equal(("Hand,Battlefield", "2/4", true), (Zones(game, scout, it), PT(game, it), Tapped(game, it)));
        Count(game, it, "+1/+1", grown);
        var cards = new[] { ("Gem", "{3}"), ("Relic", "{2}"), ("Ore", "{1}") }.Select(x => Held(game, Thing(x.Item1, x.Item2, "Artifact"))).ToArray();
        Held(game, Thing("Rune", "{1}", "Enchantment"));
        Strike(game);
        Assert.Equal((offered, gem, grown == 1 ? Zone.Hand : Zone.Battlefield, 18 - grown), (Offer(game), In(game, cards[0]), In(game, cards[1]), Life(game, P1)));
    }

    [Fact]
    public void Mirko_grows_with_surveillance_and_returns_what_is_weaker()
    {
        var game = Start(new Do("One|Two"));
        var it = Play(game, "Mirko, Obsessive Theorist", "{1}{U}{B}");
        Assert.Equal("1/3 Flying,Vigilance", Is(game, it));
        var (one, two) = (Grave(game, Creature("One", 1, 1)), Grave(game, Creature("Two", 2, 1)));
        Grave(game, Creature("One", 1, 1), P1);
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Graveyard", Zones(game, one, two));
        As(game, "Curate", "{1}{U}");
        Assert.Equal("2/4", PT(game, it));
        Turn(game, P1, Step.End);
        Assert.Equal("Graveyard,Graveyard", Zones(game, one, two));
        Turn(game, P0, Step.End);
        Assert.Equal(("Battlefield,Graveyard", 1, P0), (Zones(game, one, two), Counters(game, one, "finality"), Whose(game, one)));
        Dies(game, one);
        Assert.Equal(Zone.Exile, In(game, one));
    }

    [Theory]
    [InlineData("face up", true, "3/3 Deathtouch")]
    [InlineData("face down", true, "2/2")]
    [InlineData("face up", false, "")]
    public void Deathmist_Raptor_returns_either_way_when_a_permanent_of_yours_is_turned_up(string way, bool yes, string became)
    {
        var game = Start(new Do(says: way));
        var raptor = Grave(game, "Deathmist Raptor");
        var bleb = As(game, "Unblinking Bleb", "{3}", "face down");
        Assert.Equal(Zone.Graveyard, In(game, raptor));
        if (!yes) Say(game, "return this card", "no");
        TurnUp(game, bleb, "{2}{U}");
        Assert.Equal(became == "" ? Zone.Graveyard : Zone.Battlefield, In(game, raptor));
        if (became == "") return;
        Assert.Equal((became, way == "face down"), (Is(game, raptor), FaceDown(game, raptor)));
        if (way != "face down") return;
        TurnUp(game, raptor, "{4}{G}");
        Assert.Equal("4/4 Deathtouch", Is(game, raptor));
    }

    [Fact]
    public void Deathmist_Raptor_waits_for_your_own_permanents_and_may_be_cast()
    {
        var game = Start();
        Play(game, "Deathmist Raptor", "{1}{G}{G}");
        var raptor = Grave(game, "Deathmist Raptor");
        var bleb = Put(game, "Unblinking Bleb", P1);
        game.Emit(new TurnedFace(bleb, true));
        game.Emit(new TurnedFace(bleb, false));
        Settle(game);
        Assert.Equal(Zone.Graveyard, In(game, raptor));
    }

    static CardDefinition Hero(string name = "Hero") => Body(name, 3, 3, "Human", "{2}{W}") with { Supertypes = ["Legendary"] };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shaun_sends_a_Synth_copy_of_a_legendary_attacker(bool itself)
    {
        var game = Start(new Do("Hero"));
        var it = Play(game, "Shaun, Father of Synths", "{3}{U}{R}");
        var (hero, mine) = (Put(game, Hero(), P0), Mine(game));
        Put(game, Hero("Home"), P0);
        Declare(game, itself ? [it, hero, mine] : [hero, mine]);
        var synth = Tokens(game).Single();
        Assert.Equal(("Hero", "3/3 White Artifact Creature Human Synth", "Hero", true, true, false), (Offer(game), Looks(game, synth.Id), synth.Card.Name, synth.Tapped, synth.Attacking, Now(game, synth.Id).Supertypes.Contains("Legendary")));
        Strike(game);
        Assert.Equal(itself ? 20 - 3 - 3 - 2 - 3 : 20 - 3 - 2 - 3, Life(game, P1));
        As(game, "Raise the Alarm", "{1}{W}");
        Dies(game, it);
        Assert.Equal(("1/1 White Creature Soldier, 1/1 White Creature Soldier", Zone.Battlefield), (Made(game), In(game, hero)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shaun_makes_no_Synth_of_himself_and_need_not_make_one(bool alone)
    {
        var game = Start(new Do("Hero", yes: alone));
        var it = Put(game, "Shaun, Father of Synths");
        var hero = Put(game, Hero(), P0);
        Declare(game, alone ? [it] : [it, hero]);
        Assert.Empty(Tokens(game));
    }

    [Theory]
    [InlineData("itself", "2")]
    [InlineData("mine", "2")]
    [InlineData("theirs", "2")]
    [InlineData("down", "")]
    public void Unblinking_Bleb_scries_when_anything_is_turned_face_up(string which, string scried)
    {
        var game = Start();
        var it = which == "itself" ? As(game, "Unblinking Bleb", "{3}", "face down") : Play(game, "Unblinking Bleb", "{3}{U}");
        Assert.Equal((which == "itself" ? "2/2" : "1/3", ""), (PT(game, it), Scried(game)));
        var other = which == "theirs" ? Foe(game) : Mine(game);
        if (which == "itself") TurnUp(game, it, "{2}{U}");
        else
        {
            game.Emit(new TurnedFace(other, true));
            Settle(game);
            Assert.Equal("", Scried(game));
            if (which != "down") game.Emit(new TurnedFace(other, false));
            Settle(game);
        }
        Assert.Equal(scried, Scried(game));
    }

    [Theory]
    [InlineData(true, 4, "Hand,Graveyard", "3-0")]
    [InlineData(false, 4, "Hand,Graveyard", "3-0")]
    [InlineData(true, 5, "Graveyard,Hand", "1-0")]
    public void Aisha_casts_a_sorcery_as_dear_as_her_combat_damage_for_nothing(bool player, int power, string zones, string flow)
    {
        var game = Start(new Do("Lava Axe|Divination|P1"));
        var it = Play(game, "Aisha of Sparks and Smoke", "{1}{R}{R}");
        Pool(game, "{W}");
        As(game, "Opt", "{U}");
        Assert.Equal("5/3", PT(game, it));
        Turn(game, P0);
        Count(game, it, "+1/+1", power - 4);
        var foe = Foe(game, 1, 9);
        var (axe, draw) = (Held(game, "Lava Axe"), Held(game, "Divination"));
        Held(game, "Shock");
        Pool(game, "{W}");
        game.Take(Abilities(game, it).Single(), P0);
        Settle(game);
        Assert.True(Has(game, it, "FirstStrike"));
        Hit(game, it, P1, 1, false);
        Assert.Equal(Zone.Hand, In(game, draw));
        Declare(game, it);
        if (!player) Blocks(game, (foe, it));
        Strike(game);
        Assert.Equal((zones, flow), (Zones(game, axe, draw), Flow(game)));
    }

    [Theory]
    [InlineData("Shock", "{R}", "Divination", "{2}{U}", true)]
    [InlineData("Divination", "{2}{U}", "Shock", "{R}", true)]
    [InlineData("Shock", "{R}", "Divination", "{2}{U}", false)]
    public void Gale_casts_a_card_of_the_other_type_from_the_graveyard(string cast, string cost, string buried, string price, bool paid)
    {
        var game = Start(new Do(buried + "|P1"));
        Play(game, "Gale, Waterdeep Prodigy", "{2}{U}");
        Grave(game, cast);
        var card = Grave(game, buried);
        Grave(game, buried, P1);
        Grave(game, Bear);
        var left = paid ? Symbols(price).Sum(x => int.TryParse(x, out var n) ? n : 1) : 0;
        As(game, Held(game, cast), cost + (paid ? price : ""), left: left);
        Assert.Equal((true, paid ? Zone.Exile : Zone.Graveyard, 18, paid || cast == "Divination" ? 2 : 0, 0), (Offers(game, buried), In(game, card), Life(game, P1), Hand(game), game.P0().Pool.Total));
    }

    [Fact]
    public void Gale_answers_only_spells_from_your_hand()
    {
        var game = Start(new Do("P1"));
        Put(game, "Gale, Waterdeep Prodigy");
        Grave(game, "Divination");
        var bolt = Grave(game, "Firebolt");
        Grave(game, "Shock");
        As(game, bolt, "{4}{R}{R}", "with flashback", left: 1);
        Assert.Equal((18, 0), (Life(game, P1), Times(game, "Shock")));
        Assert.Equal(18, Life(game, P1));
        Assert.Null(Offer(game, "Gale"));
    }

    [Theory]
    [InlineData(1, true, Zone.Battlefield)]
    [InlineData(1, false, Zone.Library)]
    [InlineData(2, true, Zone.Library)]
    public void Sovereigns_of_Lost_Alara_clothes_a_creature_that_attacks_alone(int attackers, bool yes, Zone zone)
    {
        var game = Start(new Do("Unholy Strength", yes: yes));
        Play(game, "Sovereigns of Lost Alara", "{4}{W}{U}");
        var (mine, other) = (Mine(game), Mine(game));
        var aura = Top(game, "Unholy Strength");
        Top(game, "Wild Growth");
        Top(game, Bear);
        Declare(game, attackers == 1 ? [mine] : [mine, other]);
        Assert.Equal((zone, attackers == 2 ? "2/2" : yes ? "5/4" : "3/3"), (In(game, aura), PT(game, mine)));
        if (zone == Zone.Battlefield) Assert.Equal((mine, "Unholy Strength"), (game.State.Object(aura).AttachedTo, Offer(game)));
        Turn(game, P1);
        Declare(game, Foe(game));
        Assert.Equal(zone, In(game, aura));
    }

    [Theory]
    [InlineData(true, Zone.Battlefield)]
    [InlineData(false, Zone.Library)]
    public void Light_Paws_fetches_another_Aura_for_one_you_cast(bool cast, Zone zone)
    {
        var game = Start(new Do("Mine|Holy Strength"));
        var it = Play(game, "Light-Paws, Emperor's Voice", "{1}{W}");
        var mine = Mine(game);
        Top(game, "Unholy Strength");
        Top(game, "Pacifism");
        var holy = Top(game, "Holy Strength");
        if (cast) As(game, "Unholy Strength", "{B}");
        else Wear(game, "Unholy Strength", mine);
        Assert.Equal((zone, "4/3", cast ? "3/4" : "2/2"), (In(game, holy), PT(game, mine), PT(game, it)));
        if (!cast) return;
        Assert.Equal((it, "Holy Strength"), (game.State.Object(holy).AttachedTo, Offer(game)));
    }

    [Fact]
    public void Amzu_makes_an_Insect_as_large_as_the_dearest_card_that_left_your_graveyard()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Amzu, Swarm's Hunger", "{3}{B}{G}");
        Assert.Equal(("3/3 Flying,Menace", "2/2 Menace"), (Is(game, it), Is(game, Mine(game, type: "Insect"))));
        Grave(game, Creature("Foe", cost: "{9}"), P1);
        Pay(game, Put(game, "Tormod's Crypt"), "{T}");
        Assert.Empty(Tokens(game));
        foreach (var value in new[] { 3, 5, 1 }) Grave(game, Creature("Ox", cost: $"{{{value}}}"));
        Say(game, "", "P0");
        Pay(game, Put(game, "Tormod's Crypt"), "{T}");
        Assert.Equal(("6/6 Black Green Creature Insect", 5), (Made(game), Counters(game, Tokens(game).Single().Id)));
        game.MoveToZone(Grave(game, Bear), Zone.Hand);
        Settle(game);
        Assert.Single(Tokens(game));
        Turn(game, P1);
        game.MoveToZone(Grave(game, Bear), Zone.Hand);
        Settle(game);
        Assert.Equal(2, Tokens(game).Count);
    }

    [Fact]
    public void Amzu_may_wait_for_a_dearer_card()
    {
        var game = Start();
        Put(game, "Amzu, Swarm's Hunger");
        Of(game).Yeses.Enqueue(false);
        game.MoveToZone(Grave(game, Creature("Cat", cost: "{1}")), Zone.Hand);
        Settle(game);
        Assert.Empty(Tokens(game));
        game.MoveToZone(Grave(game, Creature("Ox", cost: "{7}")), Zone.Exile);
        Settle(game);
        Assert.Equal("8/8 Black Green Creature Insect", Made(game));
    }

    [Theory]
    [InlineData(Zone.Hand)]
    [InlineData(Zone.Graveyard)]
    public void Mairsil_uses_each_ability_of_a_caged_card_once_a_turn(Zone zone)
    {
        var game = Start(new Do("Prodigal Sorcerer|P1"));
        Grave(game, "Divination");
        Grave(game, "Viscera Seer", P1);
        var card = Put(game, "Prodigal Sorcerer", P0, zone);
        Grave(game, Bear);
        var it = Play(game, "Mairsil, the Pretender", "{1}{U}{B}{R}");
        Assert.Equal((Zone.Exile, 1, "Prodigal Sorcerer,Test Bear"), (In(game, card), Counters(game, card, "cage"), Offer(game)));
        Pay(game, it, "{T}");
        Assert.Equal(19, Life(game, P1));
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Turn(game, P1);
        Pay(game, it, "{T}");
        Assert.Equal(18, Life(game, P1));
        var theirs = Put(game, "Viscera Seer", P1, Zone.Exile);
        Count(game, theirs, "cage", 1);
        game.Emit(new Untapped(it));
        Assert.False(Offered(game, it));
        Dies(game, it);
        Assert.Equal((Zone.Exile, 1), (In(game, card), Counters(game, card, "cage")));
        var second = Put(game, "Mairsil, the Pretender");
        Assert.True(Offered(game, second));
    }

    [Fact]
    public void Mairsil_may_cage_nothing_and_has_the_abilities_of_two_cards_each_once()
    {
        var game = Start(new Do("Viscera Seer|Food"));
        Grave(game, "Viscera Seer");
        var it = Enter(game, "Mairsil, the Pretender");
        var myr = Put(game, "Silver Myr", P0, Zone.Exile);
        Count(game, myr, "cage", 1);
        for (var i = 0; i < 2; i++) Mine(game, name: "Food");
        Pay(game, it, text: "scry 1");
        Assert.Equal((1, "1"), (On(game, "Food"), Scried(game)));
        Assert.False(Offered(game, it, "", "scry 1"));
        Assert.Equal("U", TapsFor(game, it));
        var other = Start(new Do("Ox", yes: false));
        var ox = Held(other, Creature("Ox"));
        Enter(other, "Mairsil, the Pretender");
        Assert.Equal(Zone.Hand, In(other, ox));
    }

    [Fact]
    public void Desdemona_lets_a_cheap_card_or_an_artifact_escape()
    {
        var game = Start(new Do("Robot|Junk"));
        var it = Play(game, "Desdemona, Freedom's Edge", "{2}{R}{W}");
        Assert.Equal("3/4 Vigilance", Is(game, it));
        var robot = Grave(game, Golem("Robot", 7, 7, "{5}"));
        var ox = Grave(game, Creature("Ox", cost: "{2}{G}"));
        Grave(game, Creature("Dear", cost: "{3}{G}"));
        Grave(game, Golem("Theirs"), P1);
        Declare(game, it);
        Strike(game);
        Begin(game, Step.Main2);
        Assert.Equal("Ox,Robot", Offer(game));
        Assert.False(For(game, ox, "{2}{G}"));
        Assert.False(For(game, robot, "{4}"));
        Assert.True(For(game, robot, "{5}", "with escape"));
        Of(game).Picks["exile"] = "Dear|Ox";
        As(game, robot, "{5}", "with escape");
        Assert.Equal(("Battlefield", 2, 0), (Zones(game, robot), game.P0().ZoneList(Zone.Exile).Count, game.P0().Graveyard.Count));
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Desdemona_asks_two_other_cards_of_your_graveyard_this_turn_only(int others, bool open)
    {
        var game = Start(new Do("Ox"));
        var it = Put(game, "Desdemona, Freedom's Edge");
        var ox = Grave(game, Creature("Ox", cost: "{2}{G}"));
        for (var i = 0; i < others; i++) Grave(game, Trick());
        Declare(game, it);
        Strike(game);
        Begin(game, Step.Main2);
        if (others == 3) Turn(game, P0);
        Assert.Equal(open, For(game, ox, "{2}{G}"));
    }

    [Theory]
    [InlineData(0, "P1", true)]
    [InlineData(0, "P0", false)]
    [InlineData(1, "P1", false)]
    public void Overzealous_Muscle_is_indestructible_for_a_crime_in_your_turn(int active, string target, bool lasting)
    {
        var game = Start(new Do(target));
        var it = Play(game, "Overzealous Muscle", "{4}{B}");
        Turn(game, new PlayerId(active));
        As(game, "Shock", "{R}");
        Assert.Equal(lasting, Has(game, it, "Indestructible"));
        Turn(game, P1);
        Assert.False(Has(game, it, "Indestructible"));
    }

    [Fact]
    public void Darksteel_Garrison_protects_a_land_and_strengthens_a_creature_when_it_is_tapped()
    {
        var game = Start(new Do("Forest|Mine"));
        var it = Play(game, "Darksteel Garrison", "{2}");
        var (land, mine) = (Put(game, "Forest"), Mine(game));
        Tire(game, land);
        Settle(game);
        Assert.Equal("2/2", PT(game, mine));
        OnlyAsASorcery(game, it, "{3}", "fortify");
        Pay(game, it, "{3}", "fortify");
        game.Emit(new Untapped(land));
        Assert.Equal((land, true), (game.State.Object(it).AttachedTo, Has(game, land, "Indestructible")));
        Assert.Equal("G", Makes(game, land));
        Settle(game);
        Assert.Equal("3/3", PT(game, mine));
        Turn(game, P1);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Dream_Devourer_lends_foretell_to_your_hand_and_grows_with_each_card_foretold()
    {
        var game = Start();
        var it = Play(game, "Dream Devourer", "{1}{B}");
        var (ox, elk, doom) = (Held(game, Creature("Ox", cost: "{3}{G}")), Held(game, Creature("Elk", cost: "{1}{G}{G}")), Held(game, "Doomskar"));
        var land = Held(game, "Forest");
        Assert.False(For(game, land, "{2}", "foretell"));
        Assert.False(For(game, ox, "{1}", "foretell"));
        As(game, ox, "{2}", "foretell");
        Assert.Equal(("2/3", true), (PT(game, it), FaceDown(game, ox)));
        As(game, elk, "{2}", "foretell");
        As(game, doom, "{2}", "foretell");
        Assert.Equal("6/3", PT(game, it));
        Assert.False(For(game, ox, "{1}{G}"));
        Dies(game, it);
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(For(game, ox, "{2}"));
        As(game, ox, "{1}{G}", "foretold");
        Assert.False(For(game, elk, "{1}{G}"));
        As(game, elk, "{G}{G}", "foretold");
        Assert.Equal("Battlefield,Battlefield", Zones(game, ox, elk));
        Assert.False(For(game, doom, "{1}{W}"));
        As(game, doom, "{1}{W}{W}", "foretold");
        Assert.Equal("Graveyard,Graveyard", Zones(game, ox, elk));
    }

    [Fact]
    public void Balduvian_Fallen_grows_by_the_black_and_red_mana_of_its_upkeep()
    {
        var game = Start();
        var it = Play(game, "Balduvian Fallen", "{3}{B}");
        foreach (var (land, size) in new[] { ("Swamp", "4/5"), ("Mountain", "5/5"), ("Forest", "5/5") })
        {
            var source = Put(game, land);
            foreach (var x in game.State.Battlefield.Where(x => x.Card.IsLand).ToList()) game.Emit(new Untapped(x.Id));
            Turn(game, P0, Step.Upkeep);
            Assert.Equal((size, true), (PT(game, it), Tapped(game, source)));
        }
        Assert.Equal(3, Counters(game, it, "age"));
        Turn(game, P1);
        Assert.Equal("3/5", PT(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Experiment_Twelve_doubles_what_is_turned_face_up()
    {
        var game = Start();
        var it = As(game, "Experiment Twelve", "{3}", "face down");
        Assert.Equal(("2/2", true), (PT(game, it), Has(game, it, "Ward")));
        TurnUp(game, it, "{4}{G}");
        Assert.Equal(("8/8 Trample", 4), (Is(game, it), Counters(game, it)));
        var bleb = As(game, "Unblinking Bleb", "{3}", "face down");
        TurnUp(game, bleb, "{2}{U}");
        Assert.Equal(("2/4", 1, 4), (PT(game, bleb), Counters(game, bleb), Counters(game, it)));
        var theirs = Put(game, "Unblinking Bleb", P1);
        game.Emit(new TurnedFace(theirs, true));
        game.Emit(new TurnedFace(theirs, false));
        Settle(game);
        Assert.Equal(0, Counters(game, theirs));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Giant_Beaver_rewards_a_creature_that_saddled_it(bool saddled)
    {
        var game = Start(new Do("Rider"));
        var it = Play(game, "Giant Beaver", "{3}{G}");
        var (rider, other) = (Mine(game, 3, 3, "Rider"), Mine(game, 3, 3, "Other"));
        Say(game, "saddle", "Rider");
        if (saddled)
        {
            OnlyAsASorcery(game, it, "", "saddle");
            Pay(game, it, "", "saddle");
        }
        Declare(game, it);
        Assert.Equal((saddled ? "4/4" : "3/3", "3/3", saddled ? "TU" : "UU", "4/4 Vigilance"), (PT(game, rider), PT(game, other), Turned(game, rider, other), Is(game, it)));
    }

    [Fact]
    public void Growing_Dread_strengthens_what_you_turn_face_up()
    {
        var game = Start(new Do("Ox"));
        Deck(game, "Ox:3 Elk:3");
        Turn(game, P1);
        Play(game, "Growing Dread", "{G}{U}");
        var made = game.State.Battlefield.Single(x => x.FaceDown);
        Assert.Equal("2/2", PT(game, made.Id));
        TurnUp(game, made.Id, "{3}");
        Assert.Equal(("3/3", 1), (PT(game, made.Id), Counters(game, made.Id)));
        var theirs = Put(game, "Unblinking Bleb", P1);
        game.Emit(new TurnedFace(theirs, true));
        game.Emit(new PriorityGiven(P1));
        Pool(game, "{2}{U}", P1);
        game.Take(game.LegalActions(P1).OfType<TurnFaceUp>().Single(x => x.Permanent == theirs), P1);
        Settle(game);
        Assert.Equal((false, 0), (FaceDown(game, theirs), Counters(game, theirs)));
    }

    [Fact]
    public void Warping_Wurm_gains_a_counter_each_time_it_phases_in()
    {
        var game = Start();
        var it = Play(game, "Warping Wurm", "{2}{G}{U}");
        bool Out() => game.State.Object(it).PhasedOut;
        Turn(game, P1, Step.Untap, Step.Upkeep);
        Assert.False(Out());
        Turn(game, P0, Step.Untap);
        Assert.Equal((true, 0), (Out(), Counters(game, it)));
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((true, 1), (Out(), Counters(game, it)));
        foreach (var land in new[] { "Forest", "Forest", "Forest", "Island" }) Put(game, land);
        Turn(game, P0, Step.Untap, Step.Upkeep);
        Assert.Equal((false, "3/3", 4), (Out(), PT(game, it), game.State.Battlefield.Count(x => x.Tapped)));
    }

    [Fact]
    public void Rhoda_grows_when_an_opposing_creature_is_tapped_but_not_to_attack()
    {
        var game = Start(new Do("P0|Foe"));
        var timin = Put(game, "Timin, Youthful Geist", P0, Zone.Library);
        var it = Play(game, "Rhoda, Geist Avenger", "{3}{W}");
        Assert.Equal(("3/3 Vigilance", Zone.Hand), (Is(game, it), In(game, timin)));
        var (foe, elf) = (Foe(game), Put(game, "Llanowar Elves", P1));
        Tire(game, Mine(game), Stone(game, P1));
        Settle(game);
        Assert.Equal(0, Counters(game, it));
        Turn(game, P1);
        Assert.Equal("Foe", Declare(game, foe));
        Assert.Equal((true, 0), (Tapped(game, foe), Counters(game, it)));
        game.TapsForManaByHand = [P1];
        game.Emit(new PriorityGiven(P1));
        game.Take(game.LegalActions(P1).OfType<TapForMana>().Single(x => x.Source == elf), P1);
        game.TapsForManaByHand = [];
        Settle(game);
        Assert.Equal(1, Counters(game, it));
        game.Emit(new Untapped(foe));
        Put(game, "Timin, Youthful Geist");
        Turn(game, P0, Step.BeginCombat);
        Assert.Equal((true, 2), (Tapped(game, foe), Counters(game, it)));
    }

    [Theory]
    [InlineData(true, "18:16", 1)]
    [InlineData(false, "20:18", 0)]
    public void The_Twelfth_Doctor_demonstrates_the_first_spell_from_elsewhere(bool yes, string lives, int counters)
    {
        var game = Start(new Do("P1", yes: yes), new Do("P0"));
        var it = Play(game, "The Twelfth Doctor", "{3}{U}{R}");
        As(game, "Shock", "{R}");
        Assert.Equal(("20:18", 0), (Lives(game), Counters(game, it)));
        Gain(game, 2, P1);
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        Assert.Equal((lives, counters), (Lives(game), Counters(game, it)));
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        Assert.Equal(counters, Counters(game, it));
        Turn(game, P0);
        As(game, Grave(game, "Firebolt"), "{4}{R}", "with flashback");
        Assert.Equal(2 * counters, Counters(game, it));
    }

    [Fact]
    public void The_Twelfth_Doctor_grows_when_you_copy_a_spell_by_other_means()
    {
        var game = Start(new Do("Shock|P1"));
        var it = Put(game, "The Twelfth Doctor");
        As(game, "Shock", "{R}", settle: false);
        As(game, "Twincast", "{U}{U}");
        Assert.Equal((16, "5/5"), (Life(game, P1), PT(game, it)));
    }

    [Fact]
    public void Omo_makes_a_land_every_land_type_and_a_creature_every_creature_type()
    {
        var game = Start(new Do("Mountain|Mine"));
        var (land, mine, other) = (Put(game, "Mountain"), Mine(game), Put(game, "Plains"));
        var it = As(game, "Omo, Queen of Vesuva", "{2}{G}");
        Assert.Equal((1, 1, 0, "1/5"), (Counters(game, land, "everything"), Counters(game, mine, "everything"), Counters(game, other, "everything"), PT(game, it)));
        Assert.Equal(("BGRUW", "W"), (TapsFor(game, land), TapsFor(game, other)));
        Assert.Superset(new HashSet<string> { "Mountain", "Forest", "Gate", "Desert", "Locus", "Urzas" }, Now(game, land).Subtypes.ToHashSet());
        Put(game, "Goblin King");
        Put(game, "Merfolk Sovereign");
        Assert.Equal(("4/4", "Bear"), (PT(game, mine), string.Join(" ", Now(game, mine).Subtypes.Where(x => x == "Bear"))));
        Assert.DoesNotContain("Gate", Now(game, mine).Subtypes);
        Assert.DoesNotContain("Goblin", Now(game, land).Subtypes);
        Say(game, "", "Plains|Foe");
        var foe = Foe(game);
        Declare(game, it);
        Assert.Equal((1, 1), (Counters(game, other, "everything"), Counters(game, foe, "everything")));
        Dies(game, it);
        Assert.Equal(("R", "Bear"), (TapsFor(game, land), string.Join(" ", Now(game, mine).Subtypes)));
    }

    [Fact]
    public void The_War_Doctor_counts_batches_of_permanents_phased_out_and_cards_exiled()
    {
        var game = Start(new Do("Foe|P1"));
        var it = Play(game, "The War Doctor", "{2}{R}{W}");
        var (foe, other) = (Foe(game), Foe(game, 1, 1, "Other"));
        int Time() => Counters(game, it, "time");
        As(game, "Reality Ripple", "{1}{U}");
        Assert.Equal((true, 1), (game.State.Object(foe).PhasedOut, Time()));
        for (var i = 0; i < 3; i++) Grave(game, Bear, P1);
        Say(game, "", "P1");
        Pay(game, Put(game, "Tormod's Crypt"), "{T}");
        Assert.Equal(2, Time());
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        game.MoveToZone(Tokens(game, P1)[0].Id, Zone.Exile);
        Settle(game);
        Assert.Equal(2, Time());
        Say(game, "", "Other");
        Declare(game, it);
        Assert.Equal((Zone.Exile, 3), (In(game, other), Time()));
        Say(game, "", "P1");
        game.Emit(new Untapped(it));
        Declare(game, it);
        Assert.Equal(17, Life(game, P1));
        Say(game, "", "The War Doctor");
        As(game, "Reality Ripple", "{1}{U}");
        Assert.Equal((true, 3), (game.State.Object(it).PhasedOut, Time()));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void The_War_Doctor_counts_a_batch_once_and_none_it_phases_out_with(bool stays, int time)
    {
        var game = Start(new Do("Mine|Other"));
        Mine(game);
        Mine(game, name: "Other");
        var it = Put(game, "The War Doctor");
        if (stays) Play(game, "Guardian of Faith", "{1}{W}{W}");
        else As(game, "Teferi's Protection", "{2}{W}");
        Assert.Equal((stays, time), (!game.State.Object(it).PhasedOut, Counters(game, it, "time")));
        Assert.Equal(stays ? 2 : 3, game.State.All.Count(x => x.PhasedOut));
    }

    [Theory]
    [InlineData(9, "15:20")]
    [InlineData(10, "20:15")]
    [InlineData(19, "20:15")]
    [InlineData(20, "20:15")]
    public void Iron_Mastiff_bites_whom_its_roll_says(int roll, string lives)
    {
        var game = Start();
        var it = Play(game, "Iron Mastiff", "{4}");
        Count(game, it, "+1/+1", 1);
        Load(game, roll);
        Declare(game, it);
        Assert.Equal(lives, Lives(game));
        Assert.Equal(1, game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "d20"));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(20)]
    public void Iron_Mastiff_rolls_nothing_when_it_attacks_a_planeswalker(int roll)
    {
        var game = Start();
        var it = Put(game, "Iron Mastiff");
        At(game, Put(game, "Jace Beleren", P1), it);
        Load(game, roll);
        Declare(game, it);
        Assert.Equal(("20:20", 0), (Lives(game), game.Log.OfType<MTGEngine.Core.ChoiceMade>().Count(x => x.Prompt == "d20")));
    }

    [Theory]
    [InlineData("dance")]
    [InlineData("token")]
    [InlineData("original")]
    public void Dance_of_Many_and_its_token_leave_together(string leaves)
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 3, 5);
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        var it = Play(game, "Dance of Many", "{U}{U}");
        var token = Tokens(game).Single();
        Assert.Equal(("Foe", "3/5 Green Creature Bear"), (token.Card.Name, Looks(game, token.Id)));
        Assert.DoesNotContain("Soldier", Offer(game) ?? "");
        Dies(game, leaves switch { "dance" => it, "token" => token.Id, _ => foe });
        Assert.Equal(leaves == "original" ? (1, 1) : (0, 0), (Tokens(game).Count, On(game, "Dance of Many")));
    }

    [Theory]
    [InlineData("Island Island", 1)]
    [InlineData("Island Forest", 0)]
    public void Dance_of_Many_must_be_paid_for_in_your_upkeep(string lands, int left)
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        Play(game, "Dance of Many", "{U}{U}");
        foreach (var land in lands.Split(' ')) Put(game, land);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(1, On(game, "Dance of Many"));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((left, left), (On(game, "Dance of Many"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("Swamp|Island|Mountain", true, 1, 2, 1)]
    [InlineData("Swamp", true, 1, 0, 1)]
    [InlineData("Swamp|Island|Mountain", false, 0, 0, 0)]
    public void Rootweaver_Druid_shares_the_lands_an_opponent_finds(string wants, bool yes, int mine, int theirs, int shuffles)
    {
        var game = Start(null, new Do(wants, yes: yes, few: true));
        Thin(game, 0, P1);
        foreach (var land in new[] { "Swamp", "Island", "Mountain", "Taiga" }) Top(game, land, P1);
        var before = Shuffles(game, P1);
        Play(game, "Rootweaver Druid", "{2}{G}");
        var lands = game.State.Battlefield.Where(x => x.Card.IsLand).ToList();
        Assert.Equal((mine, theirs, shuffles), (lands.Count(x => x.Controller == P0), lands.Count(x => x.Controller == P1), Shuffles(game, P1) - before));
        Assert.All(lands, x => Assert.True(x.Tapped && x.Owner == P1));
        Assert.Equal(0, Shuffles(game));
    }

    [Theory]
    [InlineData(true, "Elk", "Ox")]
    [InlineData(false, "", "")]
    public void Burning_Rune_Demon_finds_two_cards_and_an_opponent_gives_you_one(bool yes, string hand, string grave)
    {
        var game = Start(new Do("Burning-Rune Demon|Ox|Elk", yes: yes), new Do("Elk"));
        foreach (var card in new[] { Creature("Ox"), Creature("Ox"), Creature("Elk"), Named("Burning-Rune Demon") }) Top(game, card);
        var it = Play(game, "Burning-Rune Demon", "{4}{B}{B}");
        Assert.Equal(("6/6 Flying", hand, grave), (Is(game, it), HandOf(game), GraveOf(game)));
        Assert.Equal(44 - (yes ? 2 : 0), Library(game));
    }

    [Fact]
    public void Burning_Rune_Demon_needs_two_different_names()
    {
        var game = Start(new Do("Ox"));
        Thin(game, 0);
        Top(game, Creature("Ox"));
        Top(game, Creature("Ox"));
        Top(game, "Burning-Rune Demon");
        Play(game, "Burning-Rune Demon", "{4}{B}{B}");
        Assert.Equal(("", "", 3), (HandOf(game), GraveOf(game), Library(game)));
    }

    [Fact]
    public void Liege_of_the_Tangle_awakens_lands_for_as_long_as_they_have_the_counter()
    {
        var game = Start(new Do("Forest|Island"));
        var it = Play(game, "Liege of the Tangle", "{6}{G}{G}");
        Assert.Equal("8/8 Trample", Is(game, it));
        ObjectId[] lands = [Put(game, "Forest"), Put(game, "Island"), Put(game, "Plains")];
        Put(game, "Mountain", P1);
        Declare(game, it);
        Strike(game);
        Assert.Equal(("1,1,0", "Forest,Island,Plains"), (Counted(game, "awakening", lands), Offer(game)));
        Assert.Equal(("8/8 Green Creature Land Elemental Forest", "8/8 Green Creature Land Elemental Island", "Colorless Land Plains"), (Looks(game, lands[0]), Looks(game, lands[1]), Looks(game, lands[2])));
        Assert.Equal("U", TapsFor(game, lands[1]));
        Dies(game, it);
        Turn(game, P1);
        Count(game, lands[0], "awakening", -1);
        Assert.Equal(("Colorless Land Forest", "8/8"), (Looks(game, lands[0]), PT(game, lands[1])));
        Count(game, lands[2], "awakening", 1);
        Assert.Equal("Colorless Land Plains", Looks(game, lands[2]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cass_passes_on_the_Auras_and_Equipment_of_a_dead_creature(bool itself)
    {
        var game = Start(new Do("Heir|Unholy Strength|Holy Strength|Bonesplitter|Vulshok Morningstar"));
        var it = Play(game, "Cass, Hand of Vengeance", "{2}{R}{W}");
        Assert.Equal("4/3 Vigilance", Is(game, it));
        var (heir, mine) = (Mine(game, name: "Heir"), itself ? it : Mine(game));
        ObjectId[] worn = [Wear(game, "Unholy Strength", mine), Wear(game, "Holy Strength", mine), Wear(game, "Bonesplitter", mine), Wear(game, "Vulshok Morningstar", mine)];
        var curse = Wear(game, "Pacifism", mine, P1);
        Grave(game, "Armadillo Cloak");
        Dies(game, mine);
        Assert.All(worn, x => Assert.Equal(heir, game.State.Object(x).AttachedTo));
        Assert.Equal((Zone.Graveyard, "9/7", 0), (In(game, curse), PT(game, heir), On(game, "Armadillo Cloak")));
    }

    [Theory]
    [InlineData("bare")]
    [InlineData("theirs")]
    public void Cass_has_nothing_from_a_bare_or_foreign_creature(string which)
    {
        var game = Start(new Do("Heir"));
        Put(game, "Cass, Hand of Vengeance");
        Mine(game, name: "Heir");
        var dying = which == "bare" ? Mine(game) : Foe(game);
        var aura = which == "bare" ? Grave(game, "Unholy Strength") : Wear(game, "Unholy Strength", dying);
        Dies(game, dying);
        Assert.Equal((Zone.Graveyard, null), (In(game, aura), Offer(game)));
    }

    [Fact]
    public void Goblin_Plate_Mail_is_worn_by_the_army_it_amasses()
    {
        var game = Start(new Do("Mine"));
        Assert.False(For(game, Held(game, "Goblin Plate Mail"), "{1}{G}"));
        var it = As(game, "Goblin Plate Mail", "{1}{R}");
        var army = Tokens(game).Single().Id;
        Assert.Equal(("2/1 Black Creature Army Goblin", 1, true, army), (Looks(game, army), Counters(game, army), Has(game, army, "Menace"), game.State.Object(it).AttachedTo));
        var second = As(game, "Goblin Plate Mail", "{1}{B}");
        Assert.Equal(("4/2", army, 1), (PT(game, army), game.State.Object(second).AttachedTo, Tokens(game).Count));
        var mine = Mine(game);
        Pay(game, it, "{4}", "equip");
        Assert.Equal(("3/2", "3/2"), (PT(game, mine), PT(game, army)));
    }

    [Fact]
    public void Secret_Invasion_replaces_a_creature_until_the_Aura_leaves()
    {
        var game = Start(new Do("Mine|Foe"));
        var (mine, foe) = (Mine(game), Foe(game, 5, 6, type: "Giant", cost: "{4}{R}", keywords: "Flying"));
        var it = Held(game, "Secret Invasion");
        As(game, it, "{1}{U}{U}");
        Assert.Equal((Zone.Exile, "5/6 Red Creature Giant", "Foe", P0), (In(game, foe), Looks(game, mine), Characteristics.AsCopied(game.State, game.State.Object(mine)).Card.Name, Whose(game, mine)));
        Assert.True(Has(game, mine, "Ward") && Has(game, mine, "Flying"));
        Assert.Equal("Foe", Offer(game));
        As(game, "Murder", "{1}{B}{B}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, mine));
        Dies(game, it);
        Assert.Equal((Zone.Battlefield, P1, "2/2 Green Creature Bear"), (In(game, foe), Whose(game, foe), Looks(game, mine)));
    }

    [Theory]
    [InlineData("first", "Cat,Elk", "Ape,Dog,Ox")]
    [InlineData("second", "Ape,Dog,Ox", "Cat,Elk")]
    public void Curator_of_Destinies_has_an_opponent_choose_between_a_hidden_and_an_open_pile(string chosen, string hand, string grave)
    {
        var game = Start(new Do("Elk|Cat"), new Do(says: chosen == "first" ? "face-down" : "Ox"));
        Deck(game, "Ox:1 Elk:1 Cat:1 Dog:1 Ape:1 Cow:1");
        Foe(game);
        var it = Play(game, "Curator of Destinies", "{4}{U}{U}");
        Assert.Equal(("5/5 Flying", hand, grave, "Cow"), (Is(game, it), HandOf(game), GraveOf(game), TopOf(game, 1)));
        var shown = string.Join("/", Of(game, P1).Asked.OfType<ChooseOne>().Single().Options);
        Assert.Contains("Ox", shown);
        Assert.DoesNotContain("Elk", shown);
    }

    [Fact]
    public void Curator_of_Destinies_cannot_be_countered()
    {
        var game = Start(null, new Do("Curator of Destinies"));
        var it = Play(game, "Curator of Destinies", "{4}{U}{U}", settle: false);
        As(game, "Counterspell", "{U}{U}", by: P1);
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Storm_Herald_clothes_your_creatures_until_your_next_end_step()
    {
        var game = Start(new Do("Unholy Strength|Holy Strength|Mine"));
        var mine = Mine(game);
        Foe(game);
        ObjectId[] auras = [Grave(game, "Unholy Strength"), Grave(game, "Holy Strength")];
        var (wild, left) = (Grave(game, "Wild Growth"), Grave(game, "Unholy Strength", P1));
        var it = Play(game, "Storm Herald", "{2}{R}");
        Assert.Equal(("3/2 Haste", "5/5", "Graveyard,Graveyard"), (Is(game, it), PT(game, mine), Zones(game, wild, left)));
        Dies(game, auras[0]);
        Assert.Equal(Zone.Exile, In(game, auras[0]));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Battlefield, In(game, auras[1]));
        Turn(game, P0, Step.End);
        Assert.Equal((Zone.Exile, "2/2"), (In(game, auras[1]), PT(game, mine)));
    }

    [Fact]
    public void Storm_Herald_may_leave_Auras_in_the_graveyard()
    {
        var game = Start(new Do("Holy Strength", few: true));
        var (unholy, holy) = (Grave(game, "Unholy Strength"), Grave(game, "Holy Strength"));
        var it = Put(game, "Storm Herald");
        Settle(game);
        Assert.Equal(("Graveyard,Battlefield", "4/4"), (Zones(game, unholy, holy), PT(game, it)));
        Begin(game, Step.End);
        Assert.Equal("Graveyard,Exile", Zones(game, unholy, holy));
    }

    [Fact]
    public void Ordeal_of_Nylea_is_sacrificed_for_lands_at_the_third_counter()
    {
        var game = Start(new Do("Mine|Forest|Island"));
        var mine = Mine(game);
        Top(game, "Island");
        var it = Play(game, "Ordeal of Nylea", "{1}{G}");
        Declare(game, mine);
        Assert.Equal((1, Zone.Battlefield, 0), (Counters(game, mine), In(game, it), On(game, "Forest")));
        Count(game, mine, "+1/+1", 1);
        Assert.Equal(Zone.Battlefield, In(game, it));
        game.Emit(new CombatEnded());
        game.Emit(new Untapped(mine));
        Declare(game, mine);
        var lands = game.State.Battlefield.Where(x => x.Card.IsLand).ToList();
        Assert.Equal((3, Zone.Graveyard, 2, true, 1), (Counters(game, mine), In(game, it), lands.Count, lands.All(x => x.Tapped && x.Controller == P0), Shuffles(game) - 1));
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public void Ordeal_of_Nylea_rewards_any_sacrifice_but_no_destruction(bool sacrificed, int lands)
    {
        var game = Start(new Do("Ordeal of Nylea|Forest"));
        var it = Wear(game, "Ordeal of Nylea", Mine(game));
        if (sacrificed) Pay(game, Put(game, "Claws of Gix"), "{1}");
        else Dies(game, it);
        Assert.Equal((Zone.Graveyard, lands), (In(game, it), On(game, "Forest")));
    }

    [Theory]
    [InlineData("Forest Ox:5 Elk:4 Forest Cat:3 Dog:9", "Cat,Elk,Ox", "Forest,Forest", "Dog", 17)]
    [InlineData("Ox:2 Dog:9", "Ox", "", "Dog", 19)]
    public void Demonlord_Belzenlok_digs_on_while_the_cards_are_dear(string deck, string hand, string exile, string top, int life)
    {
        var game = Start();
        Deck(game, deck);
        var it = Play(game, "Demonlord Belzenlok", "{4}{B}{B}");
        Assert.Equal(("6/6 Flying,Trample", hand, exile, top, life), (Is(game, it), HandOf(game), ExileOf(game), TopOf(game, 1), Life(game)));
    }

    [Fact]
    public void Black_Cat_steals_two_of_nine_cards_to_play_with_any_mana()
    {
        var game = Start(new Do("P1|Ruby|Mountain"));
        var ruby = Top(game, Creature("Ruby", 3, 3, cost: "{1}{R}"), P1);
        var land = Top(game, "Mountain", P1);
        Deck(game, "Ox:1 Elk:1 Cat:1", P1);
        var low = Library(game, P1);
        Play(game, "Black Cat, Cunning Thief", "{3}{B}{B}");
        Assert.Equal(("Mountain,Ruby", true, true, low - 2, "Cat,Elk,Ox,Plains,Plains,Plains,Plains"), (ExileOf(game, P1), FaceDown(game, ruby), FaceDown(game, land), Library(game, P1), Bottoms(game, 7, P1)));
        Assert.Equal(9, Of(game).Asked.OfType<ChooseTargets>().Last(x => x.Candidates.Count > 2).Candidates.Count);
        Turn(game, P1);
        Assert.False(For(game, ruby, "{1}{R}", by: P1));
        Dies(game, game.State.Battlefield.Single().Id);
        Turn(game, P0);
        game.Emit(new PriorityGiven(P0));
        game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == land), P0);
        As(game, ruby, "{1}{U}");
        Assert.Equal((P0, P0, "3/3"), (Whose(game, land), Whose(game, ruby), PT(game, ruby)));
    }

    [Theory]
    [InlineData("Ruby", true)]
    [InlineData("Mountain", false)]
    public void Thief_of_Sanity_takes_one_of_three_cards_to_cast(string wants, bool castable)
    {
        var game = Start(new Do(wants));
        var it = Play(game, "Thief of Sanity", "{1}{U}{B}");
        Assert.Equal("2/2 Flying", Is(game, it));
        Deck(game, "Ox:1 Mountain", P1);
        Top(game, Creature("Ruby", 3, 3, cost: "{1}{R}"), P1);
        Deck(game, "Elk:1", P0);
        Declare(game, it);
        Strike(game);
        var taken = game.State.Player(P1).ZoneList(Zone.Exile).Single();
        Assert.Equal((wants, true, 2, "Mountain,Ox,Ruby", "Plains"), (game.State.Object(taken).Card.Name, FaceDown(game, taken), game.P1().Graveyard.Count, Offer(game), TopOf(game, 1, P1)));
        game.Emit(new ControlChanged(it, P1));
        Assert.False(CanCast(game, taken, P1));
        Turn(game, P0);
        Assert.Equal(castable, For(game, taken, "{1}{U}"));
        Assert.Equal(castable, CanCast(game, taken));
    }

    [Theory]
    [InlineData("mine", true, 1)]
    [InlineData("stolen", true, 1)]
    [InlineData("none", false, 1)]
    public void Sword_of_Hearth_and_Home_blinks_a_creature_and_brings_a_land(string which, bool blinks, int lands)
    {
        var game = Start(new Do("Bearer"));
        var it = Play(game, "Sword of Hearth and Home", "{3}");
        var (bearer, ox) = (Mine(game, name: "Bearer"), Mine(game, name: "Ox"));
        Foe(game);
        Pay(game, it, "{2}", "equip");
        Assert.Equal(("4/4", true, true), (PT(game, bearer), Has(game, bearer, "ProtectionFromGreen") || Has(game, bearer, "Protection"), game.State.Object(it).AttachedTo == bearer));
        Count(game, ox, "+1/+1", 2);
        if (which == "stolen") game.Emit(new ControlChanged(ox, P1));
        Say(game, "target", which == "none" ? "" : "Ox");
        Declare(game, bearer);
        var shuffles = Shuffles(game);
        Strike(game);
        Assert.Equal((blinks ? 0 : 2, P0, lands, 1), (Counters(game, ox), Whose(game, ox), On(game, "Forest"), Shuffles(game) - shuffles));
    }

    [Fact]
    public void Necrotic_Plague_goes_from_one_sides_creatures_to_the_others()
    {
        var game = Start(new Do("Foe|Second"), new Do("Mine"));
        var (foe, second, mine) = (Foe(game), Foe(game, name: "Second"), Mine(game));
        var it = Play(game, "Necrotic Plague", "{2}{B}{B}");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, foe));
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", mine, P0, "Mine"), (Zones(game, foe, mine), game.State.Object(it).AttachedTo, Whose(game, it), Offer(game, who: P1)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(("Graveyard,Battlefield", second, P0), (Zones(game, mine, second), game.State.Object(it).AttachedTo, Whose(game, it)));
        Dies(game, second);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Theory]
    [InlineData("Ox", "Elk")]
    [InlineData("Elk", "Ox")]
    public void Plargg_and_Nassari_cast_what_the_opponent_leaves(string denied, string cast)
    {
        var game = Start(new Do("Ox|Elk|P1"), new Do(denied));
        var it = Play(game, "Plargg and Nassari", "{3}{R}{R}");
        var (ox, elk) = (Deck(game, "Forest Ox:7 Cat:1")[1], Deck(game, "Plains Plains Elk:8 Dog:1", P1)[2]);
        Pool(game, "");
        Turn(game, P1, Step.Upkeep);
        Assert.Equal("Library,Library", Zones(game, ox, elk));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((cast == "Ox" ? "Battlefield,Exile" : "Exile,Battlefield", "Cat", "Dog", 1), (Zones(game, ox, elk), TopOf(game, 1), TopOf(game, 1, P1), ExileOf(game).Split(',').Count(x => x == "Forest")));
        Assert.Equal(P0, Whose(game, cast == "Ox" ? ox : elk));
        Turn(game, P1);
        Turn(game, P0);
        Assert.False(CanCast(game, denied == "Ox" ? ox : elk));
        Assert.Equal("5/4", PT(game, it));
    }

    [Theory]
    [InlineData("Ox", "Elk", "Ox", "")]
    [InlineData("Ox", "Cow", "Ox", "Cow")]
    [InlineData("Elk", "Ox", "", "")]
    public void Conundrum_Sphinx_gives_each_player_the_card_they_named(string mine, string theirs, string hand, string other)
    {
        var game = Start(new Do(says: mine), new Do(says: theirs));
        var it = Play(game, "Conundrum Sphinx", "{2}{U}{U}");
        Assert.Equal("4/4 Flying", Is(game, it));
        Deck(game, "Ox:1 Elk:1");
        Deck(game, "Cow:1 Elk:1", P1);
        Declare(game, it);
        Assert.Equal((hand, other, "Elk", "Elk"), (HandOf(game), HandOf(game, P1), TopOf(game, 1), TopOf(game, 1, P1)));
        Assert.Equal((hand == "" ? "Ox" : "Forest", other == "" ? "Cow" : "Plains"), (Bottoms(game, 1), Bottoms(game, 1, P1)));
    }

    [Fact]
    public void Stangg_brings_a_twin_dressed_as_he_is_until_the_end_step()
    {
        var game = Start();
        var it = Play(game, "Stangg, Echo Warrior", "{2}{R}{G}");
        Wear(game, "Unholy Strength", it);
        Wear(game, "Bonesplitter", it);
        Wear(game, "Holy Strength", Mine(game));
        Declare(game, it);
        var twin = Tokens(game).Single(x => x.Card.Name == "Stangg Twin");
        Assert.Equal(("7/5 Red Green Creature Human Warrior", true, true, true), (Looks(game, twin.Id), twin.Tapped, twin.Attacking, Now(game, twin.Id).Supertypes.Contains("Legendary")));
        Assert.Equal("Bonesplitter,Unholy Strength", string.Join(",", Tokens(game).Where(x => x.AttachedTo == twin.Id).Select(x => x.Card.Name).Order()));
        Assert.Equal((3, "7/5"), (Tokens(game).Count, PT(game, it)));
        Strike(game);
        Assert.Equal(6, Life(game, P1));
        Turn(game, P0, Step.End);
        Assert.Equal((0, "7/5"), (Tokens(game).Count, PT(game, it)));
    }

    [Fact]
    public void Case_of_the_Gateway_Express_has_each_creature_hit_one_and_is_solved_by_three_attackers()
    {
        var game = Start(new Do("Foe"));
        ObjectId[] mine = [Mine(game), Mine(game), Mine(game)];
        var (foe, other) = (Foe(game, 1, 9), Foe(game, 1, 9, "Other"));
        var it = Play(game, "Case of the Gateway Express", "{1}{W}");
        Assert.Equal((3, 0, 3), (Damage(game, foe), Damage(game, other), game.Log.OfType<DamageDealt>().Select(x => x.Source).Distinct().Count()));
        Declare(game, mine[0], mine[1]);
        Strike(game);
        Begin(game, Step.End);
        Assert.Equal("2/2", PT(game, mine[0]));
        Turn(game, P0);
        foreach (var x in mine) game.Emit(new Untapped(x));
        Declare(game, mine);
        Strike(game);
        Assert.Equal("2/2", PT(game, mine[0]));
        Begin(game, Step.End);
        Assert.Equal(("3/2", "1/9"), (PT(game, mine[0]), PT(game, foe)));
        Turn(game, P1);
        Assert.Equal("3/2", PT(game, mine[2]));
        Assert.Equal(Zone.Battlefield, In(game, it));
    }

    [Fact]
    public void Vaevictis_Asmadi_trades_a_permanent_of_each_player_for_the_top_of_their_library()
    {
        var game = Start(new Do("Stone|Rock"));
        var (stone, rock, foe) = (Stone(game), Stone(game, P1, "Rock"), Foe(game));
        var it = Play(game, "Vaevictis Asmadi, the Dire", "{3}{B}{R}{G}");
        Assert.Equal("6/6 Flying", Is(game, it));
        var ox = Deck(game, "Ox:5 Elk:1")[0];
        var rune = Deck(game, "Rune:1:Instant Elk:1", P1)[0];
        Declare(game, it);
        Assert.Equal(("Graveyard,Graveyard,Battlefield", "Battlefield,Library"), (Zones(game, stone, rock, foe), Zones(game, ox, rune)));
        Assert.Equal((P0, "Elk", "Rune", 2), (Whose(game, ox), TopOf(game, 1), TopOf(game, 1, P1), game.Log.OfType<Sacrificed>().Count()));
    }

    [Fact]
    public void Vaevictis_Asmadi_does_nothing_if_a_player_has_no_permanent()
    {
        var game = Start(new Do("Stone"));
        var stone = Stone(game);
        var it = Put(game, "Vaevictis Asmadi, the Dire");
        Declare(game, it);
        Assert.Equal((Zone.Battlefield, 2), (In(game, stone), game.State.Battlefield.Count()));
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Vengeful_Villagers_tap_a_creature_and_stun_it_for_a_sacrifice(bool yes, int stun)
    {
        var game = Start(new Do("Foe|Stone", yes: yes));
        var it = Play(game, "Vengeful Villagers", "{3}{W}");
        var (stone, foe) = (Stone(game), Foe(game));
        Mine(game);
        Declare(game, it);
        Assert.Equal((true, stun, yes ? Zone.Graveyard : Zone.Battlefield, Zone.Battlefield), (Tapped(game, foe), Counters(game, foe, "stun"), In(game, stone), In(game, it)));
        Turn(game, P1, Step.Untap);
        Assert.Equal((yes, 0), (Tapped(game, foe), Counters(game, foe, "stun")));
    }

    [Theory]
    [InlineData(2, Zone.Battlefield)]
    [InlineData(3, Zone.Hand)]
    public void Meren_returns_a_creature_as_cheap_as_her_experience(int value, Zone zone)
    {
        var game = Start(new Do("Ox"));
        Play(game, "Meren of Clan Nel Toth", "{2}{B}{G}");
        var ox = Grave(game, Creature("Ox", cost: $"{{{value}}}"));
        As(game, "Raise the Alarm", "{1}{W}");
        foreach (var token in Tokens(game)) Dies(game, token.Id);
        Dies(game, Foe(game));
        Assert.Equal((2, 0), (game.P0().CountersOf("experience"), game.P1().CountersOf("experience")));
        Turn(game, P1, Step.End);
        Assert.Equal(Zone.Graveyard, In(game, ox));
        Turn(game, P0, Step.End);
        Assert.Equal(zone, In(game, ox));
    }

    [Theory]
    [InlineData(5, "WWWWW", "5-0", 20, true)]
    [InlineData(5, "WWLWW", "4-0", 18, false)]
    [InlineData(2, "WWWWW", "2-0", 20, false)]
    [InlineData(3, "LLL", "0-0", 14, false)]
    public void Yusri_flips_for_cards_damage_and_free_spells(int number, string coins, string flow, int life, bool free)
    {
        var game = Start(new Do(number: number));
        var it = Play(game, "Yusri, Fortune's Flame", "{1}{U}{R}");
        Assert.Equal("2/3 Flying", Is(game, it));
        var ox = Held(game, Creature("Ox", cost: "{7}{G}"));
        Toss(game, coins);
        Declare(game, it);
        Assert.Equal((flow, life), (Flow(game), Life(game)));
        Strike(game);
        Begin(game, Step.Main2);
        Pool(game, "");
        game.Emit(new PriorityGiven(P0));
        Assert.Equal(free, game.LegalActions(P0).OfType<CastSpell>().Any(x => x.Card == ox));
        if (!free) return;
        game.Take(game.LegalActions(P0).OfType<CastSpell>().First(x => x.Card == ox), P0);
        Settle(game);
        Assert.Equal(Zone.Battlefield, In(game, ox));
        var late = Held(game, Creature("Late", cost: "{7}{G}"));
        Turn(game, P0);
        Pool(game, "");
        Assert.DoesNotContain(game.LegalActions(P0), x => x is CastSpell cast && cast.Card == late);
    }

    [Fact]
    public void A_creature_with_a_bestowed_one_on_it_is_enchanted_and_modified()
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game);
        Put(game, "A Tale for the Ages");
        Put(game, "Kodama of the West Tree");
        Put(game, "Koll, the Forgemaster");
        Put(game, "Hateful Eidolon");
        Assert.Equal("2/2", Is(game, mine));
        var aura = Way(game, "Hopeful Eidolon", "{3}{W}", "with bestow");
        Assert.Equal("5/5 Lifelink,Trample", Is(game, mine));
        Dies(game, mine);
        Assert.Equal((Zone.Hand, Zone.Battlefield, "1-0"), (In(game, mine), In(game, aura), Flow(game)));
    }

    [Theory]
    [InlineData(3, 0, 3)]
    [InlineData(4, 2, 2)]
    public void Turtles_Forever_finds_four_heroes_or_none(int heroes, int found, int left)
    {
        var game = Start(new Do("A|B|C|D"), new Do("A|B"));
        Thin(game, 0);
        foreach (var name in "ABCD".Take(heroes)) Top(game, Hero(name.ToString()));
        As(game, "Turtles Forever", "{3}{W}");
        Assert.Equal((found, left), (Hand(game), Library(game)));
    }

    [Fact]
    public void Who_separates_into_a_hidden_and_an_open_pile_is_told_which_is_chosen()
    {
        var game = Start();
        Enter(game, "Curator of Destinies");
        Assert.Equal(1, Times(game, "the first pile, the face-down one"));
    }

    [Theory]
    [InlineData("Runed Stalactite", "4/4")]
    [InlineData("Amorphous Axe", "6/3")]
    [InlineData("Arachnoform", "5/5")]
    [InlineData("Bonesplitter", "4/2")]
    public void Goblin_King_rules_what_is_every_creature_type(string attachment, string size)
    {
        var game = Start();
        var mine = Mine(game);
        Put(game, "Goblin King");
        Assert.Equal("2/2", PT(game, mine));
        var worn = Wear(game, attachment, mine);
        Assert.Equal(size, PT(game, mine));
        Dies(game, worn);
        Assert.Equal("2/2", PT(game, mine));
    }

    [Fact]
    public void Goblin_King_rules_what_Maskwood_Nexus_makes_every_creature_type()
    {
        var game = Start();
        var (mine, foe) = (Mine(game), Foe(game));
        Put(game, "Goblin King");
        Put(game, "Maskwood Nexus");
        Assert.Equal(("3/3", "2/2"), (PT(game, mine), PT(game, foe)));
    }

    [Theory]
    [InlineData("second", "Plains,Foe")]
    [InlineData("bottom", "Plains,Plains")]
    public void Wan_Shi_Tong_has_the_owner_shelve_a_permanent_and_makes_Spirits_for_it(string where, string top)
    {
        var game = Start(new Do("Foe"), new Do(no: where == "bottom" ? "second from the top" : null));
        var foe = Foe(game);
        Put(game, "Plains", P1);
        var it = Play(game, "Wan Shi Tong, All-Knowing", "{3}{U}{U}");
        Assert.Equal(("4/4 Flying", Zone.Library, top), (Is(game, it), In(game, foe), TopOf(game, 2, P1)));
        Assert.Equal(where == "bottom", Bottoms(game, 1, P1) == "Foe");
        Assert.Equal("1/1 Colorless Creature Spirit, 1/1 Colorless Creature Spirit", Made(game));
    }

    [Fact]
    public void Wan_Shi_Tong_makes_two_Spirits_for_each_time_cards_go_into_a_library()
    {
        var game = Start(new Do("Soldier Token|Soldier|Ox|Elk"));
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        Put(game, "Wan Shi Tong, All-Knowing");
        game.CheckStateAndTriggers();
        Settle(game);
        Assert.Equal((1, 0), (Tokens(game, P1).Count, Tokens(game).Count));
        As(game, "Opt", "{U}");
        Assert.Empty(Tokens(game));
        for (var i = 0; i < 3; i++) Grave(game, Creature("Ox"), P1);
        Say(game, "", "P1");
        As(game, "Reminisce", "{2}{U}");
        Assert.Equal((2, 0), (Tokens(game).Count, game.P1().Graveyard.Count));
        var (spirit, foe, bird) = (Tokens(game)[0].Id, Foe(game), Foe(game, name: "Ghost", type: "Spirit"));
        game.Emit(new SummoningSicknessCleared(P0));
        Assert.Equal("Spirit", Declare(game, spirit)[..6]);
        Assert.Equal("Ghost", Blocks(game, (foe, spirit), (bird, spirit)));
        Turn(game, P1);
        Declare(game, foe, bird);
        Combat(game, Step.DeclareBlockers, [], (Tokens(game)[1].Id, foe));
        Assert.Null(game.State.Object(Tokens(game)[1].Id).Blocking);
    }

    [Fact]
    public void Ranar_foretells_the_first_card_of_a_turn_for_nothing_and_raises_a_Spirit()
    {
        var game = Start();
        var it = Play(game, "Ranar the Ever-Watchful", "{2}{W}{U}");
        Assert.Equal("2/3 Flying,Vigilance", Is(game, it));
        var (first, second) = (Held(game, "Doomskar"), Held(game, "Doomskar"));
        As(game, first, "", "foretell");
        Assert.Equal("1/1 White Creature Spirit", Made(game));
        Assert.True(Has(game, Tokens(game).Single().Id, "Flying"));
        Assert.False(For(game, second, "", "foretell"));
        As(game, second, "{2}", "foretell");
        Assert.Equal(2, Tokens(game).Count);
        Turn(game, P1);
        Turn(game, P0);
        Assert.True(For(game, Held(game, "Doomskar"), "", "foretell"));
    }

    [Theory]
    [InlineData("yours", 1)]
    [InlineData("theirs", 0)]
    [InlineData("two", 1)]
    [InlineData("token", 1)]
    [InlineData("graveyard", 0)]
    [InlineData("hand", 1)]
    public void Ranar_raises_a_Spirit_for_permanents_your_spells_exile_and_cards_from_your_hand(string what, int made)
    {
        var game = Start(new Do("Foe|Soldier Token|Soldier"), new Do("Mine|Ox|P0"));
        Put(game, "Ranar the Ever-Watchful");
        if (what == "token") As(game, "Raise the Alarm", "{1}{W}", by: P1);
        else { Foe(game); Foe(game, name: "Other"); }
        Mine(game);
        switch (what)
        {
            case "yours" or "token": As(game, "Swords to Plowshares", "{W}"); break;
            case "theirs": As(game, "Swords to Plowshares", "{W}", by: P1); break;
            case "two": Say(game, "", "Foe|Other"); As(game, "Ashes to Ashes", "{1}{B}{B}"); break;
            case "graveyard": Grave(game, Bear); Say(game, "", "P0"); Pay(game, Put(game, "Tormod's Crypt"), "{T}"); break;
            case "hand": Held(game, Creature("Ox")); Turn(game, P1); Play(game, "Brain Maggot", P1); break;
        }
        Settle(game);
        Assert.Equal(made, Tokens(game).Count(x => x.Card.Subtypes.Contains("Spirit")));
    }

    static ObjectId Play(Game game, string name, PlayerId by)
    {
        var id = Enter(game, name, by);
        Settle(game);
        return id;
    }

    [Theory]
    [InlineData("Pirate", 1)]
    [InlineData("Bear", 0)]
    public void Malcolm_finds_one_Treasure_for_all_Pirates_that_deal_damage_together(string type, int treasures)
    {
        var game = Start();
        var it = Play(game, "Malcolm, Keen-Eyed Navigator", "{2}{U}");
        Assert.Equal(("2/2 Flying", true), (Is(game, it), Has(game, it, "Partner")));
        var (one, two) = (Mine(game, type: type), Mine(game, type: type));
        Declare(game, one, two);
        Strike(game);
        Assert.Equal((16, treasures), (Life(game, P1), On(game, "Treasure")));
        if (type == "Bear") return;
        Hit(game, one, Foe(game), 1);
        Hit(game, one, P0, 1, false);
        Assert.Equal(1, On(game, "Treasure"));
        Hit(game, one, P1, 1, false);
        Assert.Equal((2, 2), (On(game, "Treasure"), Tokens(game).Count));
    }

    [Theory]
    [InlineData("nothing", 1)]
    [InlineData("land", 0)]
    [InlineData("spell", 0)]
    [InlineData("hand", 1)]
    [InlineData("elsewhere", 0)]
    public void Visions_of_Phyrexia_makes_a_Powerstone_if_you_played_nothing_from_exile(string played, int stones)
    {
        var game = Start();
        Play(game, "Visions of Phyrexia", "{2}{R}{R}");
        Deck(game, played == "land" ? "Swamp" : "Ox:1");
        var top = game.P0().Library[0];
        Turn(game, P0, Step.Upkeep, Step.Main1);
        Assert.Equal(Zone.Exile, In(game, top));
        Pool(game, "");
        if (played == "land") game.Take(game.LegalActions(P0).OfType<PlayLand>().Single(x => x.Card == top), P0);
        if (played == "spell") As(game, top, "{1}");
        if (played == "hand") Spell(game, "{1}");
        if (played == "elsewhere")
        {
            var doom = Held(game, "Doomskar");
            As(game, doom, "{2}", "foretell");
            Turn(game, P0);
            As(game, doom, "{1}{W}{W}", "foretold");
        }
        Begin(game, Step.End);
        Assert.Equal((stones, stones), (Tokens(game).Count, Tokens(game).Count(x => x.Tapped && x.Card.Name.StartsWith("Powerstone"))));
        Turn(game, P1, Step.End);
        Assert.Equal((stones, false), (Tokens(game).Count, CanCast(game, top)));
    }

    [Fact]
    public void Molten_Lavamancer_makes_one_Elemental_a_turn_for_burning_an_opponent_in_yours()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Molten Lavamancer", "{2}{R}");
        Hit(game, it, P1, 1);
        Hit(game, it, Foe(game, 9, 9), 1);
        Hit(game, it, P0, 1, false);
        Assert.Empty(Tokens(game));
        As(game, "Shock", "{R}");
        Assert.Equal(("3/4", "1/1 Red Creature Elemental"), (PT(game, it), Made(game)));
        As(game, "Shock", "{R}");
        Assert.Single(Tokens(game));
        Turn(game, P1);
        As(game, "Shock", "{R}");
        Assert.Single(Tokens(game));
        Turn(game, P0);
        As(game, "Shock", "{R}");
        Assert.Equal(2, Tokens(game).Count);
    }

    [Theory]
    [InlineData("emerge", 1)]
    [InlineData("other", 0)]
    [InlineData("altar", 0)]
    public void Foul_Emissary_leaves_a_Horror_when_sacrificed_for_emerge(string how, int made)
    {
        var game = Start(new Do(how == "other" ? "Mine|Ox" : "Foul Emissary|Ox"));
        Deck(game, "Rune:1:Instant Elk:1 Ox:1 Forest Dog:1");
        var it = Play(game, "Foul Emissary", "{2}{G}");
        Assert.Equal(("Ox", "Dog", "Elk,Forest,Rune"), (HandOf(game), TopOf(game, 1), Bottoms(game, 3)));
        Mine(game, cost: "{2}{G}");
        if (how == "altar") Pay(game, Put(game, "Viscera Seer"));
        else Way(game, "Elder Deep-Fiend", "{2}{U}{U}", "with emerge");
        Assert.Equal((how == "other" ? Zone.Battlefield : Zone.Graveyard, made == 1 ? "3/2 Colorless Creature Eldrazi Horror" : ""), (In(game, it), Made(game)));
    }

    [Fact]
    public void Vren_exiles_what_would_die_and_breeds_Rats_for_each_creature_exiled()
    {
        var game = Start(new Do("Foe"));
        var it = Play(game, "Vren, the Relentless", "{2}{U}{B}");
        Assert.Equal(("3/4", true), (PT(game, it), Has(game, it, "Ward")));
        var (foe, other, mine) = (Foe(game), Foe(game), Mine(game));
        Dies(game, foe);
        As(game, "Swords to Plowshares", "{W}");
        Dies(game, mine);
        game.MoveToZone(Grave(game, Bear, P1), Zone.Exile);
        game.MoveToZone(Mine(game), Zone.Exile);
        Assert.Equal("Exile,Exile,Graveyard", Zones(game, foe, other, mine));
        Begin(game, Step.End);
        Assert.Equal("3/3 Black Creature Rat, 3/3 Black Creature Rat", Made(game));
        Turn(game, P1);
        As(game, "Raise the Alarm", "{1}{W}", by: P1);
        foreach (var token in Tokens(game, P1)) Dies(game, token.Id);
        Begin(game, Step.End, P1);
        Assert.Equal(("5/5", 4), (PT(game, Tokens(game)[0].Id), Tokens(game).Count));
        Turn(game, P0, Step.End);
        Assert.Equal(4, Tokens(game).Count);
    }

    [Fact]
    public void Overlord_of_the_Boilerbilges_burns_as_it_enters_and_attacks()
    {
        var game = Start(new Do("P1"));
        var it = Play(game, "Overlord of the Boilerbilges", "{4}{R}{R}");
        Assert.Equal(("5/5 Red Creature Enchantment Avatar Horror", 16), (Looks(game, it), Life(game, P1)));
        Declare(game, it);
        Assert.Equal(12, Life(game, P1));
    }

    [Fact]
    public void Overlord_of_the_Boilerbilges_impends_for_four_turns()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game, 1, 4);
        var it = Way(game, "Overlord of the Boilerbilges", "{2}{R}{R}", "with impending");
        Assert.Equal((Zone.Graveyard, 4, false), (In(game, foe), Counters(game, it, "time"), Now(game, it).IsCreature));
        foreach (var left in new[] { 3, 2, 1, 0 })
        {
            Begin(game, Step.End);
            Assert.Equal((left, left == 0), (Counters(game, it, "time"), Now(game, it).IsCreature));
        }
    }

    [Fact]
    public void Royal_Decree_punishes_the_tapping_of_what_is_black_or_red()
    {
        var game = Start();
        var it = Play(game, "Royal Decree", "{2}{W}{W}");
        void Taps(ObjectId id, string lives)
        {
            Tire(game, id);
            Settle(game);
            Assert.Equal(lives, Lives(game));
        }
        Taps(Put(game, "Badlands", P1), "20:19");
        Taps(Put(game, "Swamp"), "19:19");
        Taps(Put(game, "Mountain", P1), "19:18");
        Taps(Put(game, "Forest", P1), "19:18");
        Taps(Foe(game, cost: "{B}"), "19:17");
        Taps(Put(game, Thing("Ruby", "{R}", "Artifact"), P0), "18:17");
        Taps(Foe(game, cost: "{W}{U}"), "18:17");
        Put(game, "Plains");
        Turn(game, P0, Step.Upkeep);
        Assert.Equal((1, Zone.Battlefield), (Counters(game, it, "age"), In(game, it)));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(Zone.Graveyard, In(game, it));
    }

    [Fact]
    public void Jaws_smells_blood_and_bites_for_each_broken_artifact()
    {
        var game = Start(new Do("Rock|Golem"), new Do("Stone"));
        var it = Play(game, "Jaws, Relentless Predator", "{3}{R}{R}");
        Assert.Equal("5/5 Haste,Trample", Is(game, it));
        Declare(game, it);
        Strike(game);
        Assert.Equal((15, 5), (Life(game, P1), On(game, "Blood")));
        Junk(game);
        Pay(game, Tokens(game)[0].Id, "{1}{T}");
        Assert.Equal((14, "1-1"), (Life(game, P1), Flow(game)));
        Stone(game, P1, "Rock");
        As(game, "Shatter", "{1}{R}");
        Assert.Equal(13, Life(game, P1));
        Put(game, Golem(), P1);
        As(game, "Shatter", "{1}{R}");
        Assert.Equal((13, 0), (Life(game, P1), On(game, "Golem", P1)));
        game.MoveToZone(Stone(game), Zone.Exile);
        Dies(game, Charm(game));
        Assert.Equal("20:13", Lives(game));
    }

    [Theory]
    [InlineData(0, "{5}{R}")]
    [InlineData(2, "{3}{R}")]
    [InlineData(7, "{R}")]
    public void Chandras_Incinerator_is_cheaper_by_the_noncombat_damage_dealt_this_turn(int damage, string cost)
    {
        var game = Start();
        var mine = Mine(game);
        Hit(game, mine, P1, 3);
        Hit(game, mine, P0, 3, false);
        Gain(game, -2, P1);
        if (damage > 1) Hit(game, Foe(game), P1, damage - 1, false);
        if (damage > 0) Hit(game, mine, P1, 1, false);
        Gain(game, 4, P1);
        Assert.Equal("6/6 Trample", Is(game, Play(game, "Chandra's Incinerator", cost)));
    }

    [Theory]
    [InlineData("Foe", 2, 3)]
    [InlineData("Jace Beleren", 0, 1)]
    public void Chandras_Incinerator_passes_burn_on_to_what_the_player_controls(string wants, int burnt, int loyalty)
    {
        var game = Start(new Do("P1"));
        var it = Put(game, "Chandra's Incinerator");
        var (foe, jace) = (Foe(game, 1, 9), Put(game, "Jace Beleren", P1));
        Mine(game);
        Then(game, "P1", wants);
        As(game, "Shock", "{R}");
        Assert.Equal((18, burnt, loyalty, "Foe,Jace Beleren"), (Life(game, P1), Damage(game, foe), Counters(game, jace, "loyalty"), Offer(game)));
        Hit(game, it, P1, 3);
        Hit(game, foe, P1, 3, false);
        Assert.Equal((burnt, loyalty), (Damage(game, foe), Counters(game, jace, "loyalty")));
    }

    [Theory]
    [InlineData("red", "{R}", "you", 3)]
    [InlineData("red", "{B}", "you", 0)]
    [InlineData("black", "{B}", "you", 3)]
    [InlineData("red", "{R}", "white", 3)]
    [InlineData("red", "{R}", "green", 0)]
    public void Mangaras_Equity_returns_the_damage_of_creatures_of_the_chosen_color(string color, string cost, string hurt, int back)
    {
        var game = Start(new Do(says: color));
        Play(game, "Mangara's Equity", "{1}{W}{W}");
        var foe = Foe(game, 1, 9, cost: cost);
        if (hurt == "you") Hit(game, foe, P0, 3, false);
        else Hit(game, foe, Mine(game, 1, 9, cost: hurt == "white" ? "{W}" : "{G}"), 3);
        Assert.Equal(back, Damage(game, foe));
        Hit(game, foe, P1, 1, false);
        Assert.Equal(back, Damage(game, foe));
    }

    [Theory]
    [InlineData("Plains Forest", Zone.Battlefield)]
    [InlineData("Forest Forest", Zone.Graveyard)]
    public void Mangaras_Equity_is_paid_for_in_your_upkeep(string lands, Zone zone)
    {
        var game = Start();
        var it = Put(game, "Mangara's Equity");
        foreach (var land in lands.Split(' ')) Put(game, land);
        Turn(game, P1, Step.Upkeep);
        Assert.Equal(Zone.Battlefield, In(game, it));
        Turn(game, P0, Step.Upkeep);
        Assert.Equal(zone, In(game, it));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Infinite_Authority_destroys_small_opponents_in_combat_and_grows(bool attacks)
    {
        var game = Start(new Do("Mine"));
        var mine = Mine(game, 0, 9);
        Play(game, "Infinite Authority", "{W}{W}{W}");
        var (small, big, hard) = (Foe(game, 1, 3), Foe(game, 1, 4, "Big"), Foe(game, 1, 1, "Hard", keywords: "Indestructible"));
        if (attacks)
        {
            Declare(game, mine);
            Blocks(game, (small, mine), (big, mine), (hard, mine));
        }
        else
        {
            Turn(game, P1);
            Declare(game, small);
            Blocks(game, (mine, small));
        }
        Combat(game, Step.CombatDamage, []);
        Assert.Equal("Battlefield,Battlefield,Battlefield", Zones(game, small, big, hard));
        Combat(game, Step.EndCombat, []);
        game.Emit(new CombatEnded());
        Assert.Equal(("Graveyard,Battlefield,Battlefield", 0), (Zones(game, small, big, hard), Counters(game, mine)));
        Begin(game, Step.End, attacks ? P0 : P1);
        Assert.Equal(1, Counters(game, mine));
    }

    [Fact]
    public void Wedding_Ring_binds_two_players_in_their_own_turns()
    {
        var game = Start(new Do("P1"));
        Play(game, "Wedding Ring", "{2}{W}{W}");
        Assert.Equal((1, 1, 1, 0), (On(game, "Wedding Ring"), On(game, "Wedding Ring", P1), Tokens(game, P1).Count, Tokens(game).Count));
        Draws(game, 1);
        Assert.Equal(("1-0", "1-0"), (Flow(game), Flow(game, P1)));
        Gain(game, 3);
        Assert.Equal("23:23", Lives(game));
        Draws(game, 1, P1);
        Gain(game, 2, P1);
        Assert.Equal(("1-0", "2-0", "23:25"), (Flow(game), Flow(game, P1), Lives(game)));
        Turn(game, P1);
        Draws(game, 2, P1);
        Gain(game, 4, P1);
        Assert.Equal(("3-0", "4-0", "27:29"), (Flow(game), Flow(game, P1), Lives(game)));
        Dies(game, Tokens(game, P1).Single().Id);
        Draws(game, 1, P1);
        Gain(game, 1, P1);
        Assert.Equal(("3-0", "27:30"), (Flow(game), Lives(game)));
    }

    [Fact]
    public void Wedding_Ring_that_was_not_cast_has_no_second()
    {
        var game = Start(new Do("P1"));
        Enter(game, "Wedding Ring");
        Turn(game, P1);
        Draws(game, 1, P1);
        Assert.Equal((0, "0-0"), (Tokens(game, P1).Count, Flow(game)));
    }

    [Fact]
    public void Ulamog_the_Defiler_returning_from_exile_counts_itself_among_the_cards_there()
    {
        var game = Start();
        var it = Put(game, "Ulamog, the Defiler", P0, Zone.Exile);
        game.MoveToZone(it, Zone.Battlefield, P0);
        Settle(game);
        Assert.Equal("17/17", PT(game, it));
    }

    [Fact]
    public void Skyclave_Apparition_gone_before_its_exile_leaves_no_Illusion()
    {
        var game = Start(new Do("Foe"));
        var foe = Foe(game);
        var it = Play(game, "Skyclave Apparition", "{1}{W}{W}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal((Zone.Exile, 0), (In(game, foe), Tokens(game, P1).Count));
    }

    [Fact]
    public void Dance_of_Many_gone_before_its_token_comes_has_no_claim_on_it()
    {
        var game = Start(new Do("Foe"));
        Foe(game);
        var it = Play(game, "Dance of Many", "{U}{U}", settle: false);
        game.CheckStateAndTriggers();
        ResolveTop(game);
        game.MoveToZone(it, Zone.Graveyard);
        Settle(game);
        Assert.Equal("2/2 Green Creature Bear", Made(game));
    }

    [Fact]
    public void The_Twelfth_Doctor_demonstrates_a_creature_as_a_token_for_each_player()
    {
        var game = Start();
        var it = Put(game, "The Twelfth Doctor");
        var raven = Held(game, "Augury Raven");
        As(game, raven, "{2}", "foretell");
        Turn(game, P1);
        Turn(game, P0);
        As(game, raven, "{1}{U}", "foretold");
        Assert.Equal((2, 1, 1, 1, 1), (On(game, "Augury Raven"), On(game, "Augury Raven", P1), Tokens(game).Count, Tokens(game, P1).Count, Counters(game, it)));
    }

    [Theory]
    [InlineData("face-down", "", "Ape,Cat,Dog,Elk,Ox")]
    [InlineData("Ox", "Ape,Cat,Dog,Elk,Ox", "")]
    public void Curator_of_Destinies_may_leave_the_hidden_pile_empty(string chosen, string hand, string grave)
    {
        var game = Start(new Do(few: true), new Do(says: chosen));
        Deck(game, "Ox:1 Elk:1 Cat:1 Dog:1 Ape:1 Cow:1");
        Enter(game, "Curator of Destinies");
        Assert.Equal((hand, grave, "Cow"), (HandOf(game), GraveOf(game), TopOf(game, 1)));
    }
}
