namespace MTGEngine.Core;

/// <summary>Combat: declaring attackers and blockers, and dealing combat damage (first strike, trample, deathtouch, lifelink).</summary>
public sealed partial class Game
{
    void DeclareAttackers()
    {
        var active = State.ActivePlayer;
        var opponents = State.OpponentsOf(active).ToList();
        if (opponents.Count == 0)
            return;
        _defender = opponents[0];
        // What may be attacked (508.1b): the defending player, the planeswalkers they control, the battles they protect.
        var defenders = AttackTargets();

        var candidates = State.Battlefield
            .Where(x => x.Controller == active && !x.Tapped)
            .Where(x =>
            {
                var traits = Characteristics.Of(State, x);
                return traits.IsCreature && (!traits.HasKeyword("Defender") || traits.Cant("AttackDespiteDefender")) && !traits.Cant("Attack") && !AttackForbidden(traits, x.Id)
                    && (!x.EnteredThisTurn || traits.HasKeyword("Haste") || traits.Cant("AttackAsThoughHaste"));
            })
            .Select(x => x.Id)
            .ToImmutableList();

        if (candidates.Count == 0)
            return;
        // "Destroy all untapped creatures that didn't attack this turn, except for creatures that couldn't attack."
        Emit(new AttackersAvailable(active, candidates));

        // Each creature with each thing it may attack: "creatures can't attack you" leaves it the planeswalkers.
        var legal = candidates.SelectMany(id => defenders.Where(at => !AttackForbidden(Characteristics.Of(State, State.Object(id)), id, at: at)).Select(at => (id, at))).ToImmutableList();
        // A creature that must attack a planeswalker or a player if able ("attacks Gideon during its controller's next turn if
        // able"), attacking, attacks that one: nothing else is offered for it (the player was offered, and silently overruled).
        var told = legal;
        legal = legal.Where(x => MustAttack(x.id, told) is not { } named || named == default || named == x.at).ToImmutableList();
        // A tax that can't be paid for the creature by itself ("can't attack you unless their controller pays {2}"): not offered either.
        if (CombatTaxes("Attack").Any())
            legal = legal.Where(x => TaxPayable(x.id, active, x.at)).ToImmutableList();
        if (legal.IsEmpty)
            return;
        // "Can't attack or block alone" (Toby's Beast): with no other creature able to attack, it isn't offered.
        if (legal.Select(x => x.id).Distinct().ToList() is [var lone] && CantAlone("Attack", lone))
            return;
        var response = Decide(new ChooseAttackers(State.BlockChoices?.LastOrDefault(x => x.Turn == State.Turn && x.Attackers)?.Chooser ?? active, candidates, defenders, legal));
        // A creature named with what it attacks attacks that, where it may; a pairing it may not is refused, and it stays home.
        var targets = new Dictionary<ObjectId, TargetRef>();
        var refused = new HashSet<ObjectId>();
        foreach (var (attacker, at) in response.Attacks ?? [])
            if (candidates.Contains(attacker) && !targets.ContainsKey(attacker) && !refused.Contains(attacker))
            {
                if (legal.Contains((attacker, at)))
                    targets[attacker] = at;
                else
                    refused.Add(attacker);
            }
        var attackers = targets.Keys.Concat((response.Objects ?? ImmutableList<ObjectId>.Empty).Where(id => candidates.Contains(id) && !refused.Contains(id))).Distinct().ToImmutableList();
        var declared = attackers;
        // Creatures that attack each combat if able do.
        attackers = attackers.AddRange(candidates.Where(id => !attackers.Contains(id) && MustAttack(id, legal) is not null));
        // "Attacks {this} if able", "attacks you if able": one that must attack a planeswalker or player attacks it where it may, whatever it was declared to attack.
        foreach (var id in attackers)
            if (MustAttack(id, legal) is { } named && named != default && legal.Contains((id, named)))
                targets[id] = named;
        attackers = SettleAttackers(attackers, candidates, active, targets, legal);
        attackers = WithAttackMinimums(attackers, candidates, active, targets, legal);
        // Whatever joined without a target attacks the defending player, or what it may attack.
        foreach (var id in attackers)
            if (!targets.ContainsKey(id))
                targets[id] = DefaultAttack(id, legal);
        // What a requirement made attack: the creatures that must, and those the engine added to the declaration.
        var required = attackers.Where(id => !declared.Contains(id) || MustAttack(id, legal) is not null).ToHashSet();
        // "No more than two creatures can attack you each combat": caps only attackers attacking the player, leaving those
        // attacking planeswalkers or battles alone; "no more than one creature can attack each combat" caps every attacker (508.1d).
        if (CombatantLimitFor("Attack", _defender, playerOnly: true) is { } mostAtPlayer)
        {
            var atPlayer = attackers.Where(id => targets[id] == TargetRef.Of(_defender)).ToList();
            if (atPlayer.Count > mostAtPlayer)
            {
                var dropped = atPlayer.OrderBy(id => required.Contains(id) ? 0 : 1).Skip(Math.Max(0, mostAtPlayer)).ToHashSet();
                attackers = attackers.RemoveAll(dropped.Contains);
            }
        }
        // "No more than one creature can attack this planeswalker each combat": caps attackers aimed at that permanent.
        foreach (var targetObj in attackers.Select(id => targets[id]).Where(t => t.IsObject).Select(t => t.Object.Value).Distinct().ToList())
            if (CombatantLimitForObject("Attack", targetObj) is { } mostAtObj)
            {
                var atObj = attackers.Where(id => targets[id] == TargetRef.Of(targetObj)).ToList();
                if (atObj.Count > mostAtObj)
                {
                    var dropped = atObj.OrderBy(id => required.Contains(id) ? 0 : 1).Skip(Math.Max(0, mostAtObj)).ToHashSet();
                    attackers = attackers.RemoveAll(dropped.Contains);
                }
            }
        if (CombatantLimitFor("Attack", _defender, playerOnly: false) is { } mostAttackers && attackers.Count > mostAttackers)
            attackers = attackers.OrderBy(id => required.Contains(id) ? 0 : 1).Take(Math.Max(0, mostAttackers)).ToImmutableList();
        // "Can only attack alone": named first it attacks by itself, otherwise it stays home while others attack.
        if (attackers.Count > 1 && attackers.Where(AttacksOnlyAlone).ToList() is { Count: > 0 } loners)
            attackers = loners.Contains(attackers[0]) ? [attackers[0]] : attackers.RemoveAll(loners.Contains);
        // "Can't attack alone."
        if (attackers.Count == 1 && CantAlone("Attack", attackers[0]))
            attackers = [];
        // "Creatures can't attack you unless their controller pays {2} for each": paid now, or they stay home.
        attackers = AfterAttackTaxes(attackers, active, targets);
        if (attackers.Count == 0)
            return;

        _attackersThisCombat = true;
        Emit(new AttackersDeclared(active, attackers, attackers.ToImmutableDictionary(id => id, id => targets[id])));
        AsTheyAttack(attackers, active);
        FormBand(attackers);
    }

    /// <summary>
    /// Banding: the attackers with banding attack as one band, with up to one attacker without it (the strongest, whose damage
    /// the band then shields); the band is blocked as a group and its controller assigns the blockers' damage among it.
    /// </summary>
    /// <summary>The keyword "bands with other legendary creatures" (Mountain Stronghold).</summary>
    public const string BandsWithOtherLegendary = "BandsWithOtherLegendaryCreatures";

    /// <summary>The keyword "bands with other creatures named [name]", the name's words run together after it (Master of the Hunt).</summary>
    public const string BandsWithOtherNamed = "BandsWithOtherNamed";

    void FormBand(ImmutableList<ObjectId> attackers)
    {
        var banding = attackers.Where(id => State.Object(id) is { } attacker && Characteristics.Of(State, attacker).HasKeyword("Banding")).ToList();
        // "Bands with other legendary creatures": with one attacker that has it, the legendary attackers attack as one band.
        if (banding.Count == 0 && attackers.Any(id => State.Object(id) is { } with && Characteristics.Of(State, with).HasKeyword(BandsWithOtherLegendary))
            && attackers.Where(id => State.Object(id) is { } legend && Characteristics.Of(State, legend).Supertypes.Contains("Legendary")).ToList() is { Count: >= 2 } legends)
        {
            Emit(new BandFormed(legends.ToImmutableList()));
            return;
        }
        // "Bands with other creatures named Wolves of the Hunt" (BandsWithOtherNamedWolvesOfTheHunt): the attackers so named band.
        if (banding.Count == 0 && attackers.Select(id => State.Object(id) is { } with ? Characteristics.Of(State, with).Keywords.FirstOrDefault(k => k.StartsWith(BandsWithOtherNamed, StringComparison.Ordinal)) : null)
                .FirstOrDefault(k => k is not null) is { } named
            && attackers.Where(id => State.Object(id) is { } one && BandsWithOtherNamed + CardDefinition.Normalize(one.Card.Name) == named).ToList() is { Count: >= 2 } namesakes)
        {
            Emit(new BandFormed(namesakes.ToImmutableList()));
            return;
        }
        if (banding.Count == 0 || attackers.Count < 2)
            return;
        var other = attackers.Where(id => !banding.Contains(id)).Select(State.Object).Where(x => x is not null).OrderByDescending(x => Characteristics.Of(State, x).Power).FirstOrDefault();
        var members = other is null ? banding : [.. banding, other.Id];
        if (members.Count >= 2)
            Emit(new BandFormed(members.ToImmutableList()));
    }

    /// <summary>"You may exert this creature as it attacks": asked for each attacker with such a line, as the attack is declared; its "when you do" is a trigger (Triggers.For).</summary>
    void AsTheyAttack(ImmutableList<ObjectId> attackers, PlayerId active)
    {
        foreach (var id in attackers)
        {
            if (State.Object(id) is not { } attacker)
                continue;
            foreach (var ability in Characteristics.AbilitiesOf(State, attacker))
            {
                // "If this creature hasn't been exerted this turn, you may exert it as it attacks": the condition, as it attacks.
                var offered = ability is EffectLine { Effect: Conditional { If: { } unless, Then: Optional asked, Else: null } } ? asked : (ability as EffectLine)?.Effect as Optional;
                if (offered is not { Effect: AsEventHappens { When: ObjectEvent { Subject: Self or null, Events: var events }, Effect: var happens } } || !events.Contains("Attacks"))
                    continue;
                if (ability is EffectLine { Effect: Conditional { If: { } condition } }
                    && Conditions.Evaluate(condition, new EffectContext(this, active, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) != true)
                    continue;
                if (!Decide(new YesNo(active, $"{Interpreter.Describe(happens)} {attacker.Card.Name} as it attacks?")).Yes)
                    continue;
                Interpreter.Execute(happens, new EffectContext(this, active, id, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance), Last: [TargetRef.Of(id)]));
            }
        }
    }

    /// <summary>
    /// Who declares <paramref name="defender"/>'s blocks: the defender, or the player an effect this turn ("you choose which
    /// creatures block this combat", the last one set) or a static ("the attacking player chooses how each creature blocks") names.
    /// </summary>
    PlayerId BlockChooser(PlayerId defender)
    {
        if (State.BlockChoices?.LastOrDefault(x => x.Turn == State.Turn && !x.Attackers && x.How is null) is { } chosen)
            return chosen.Chooser;
        foreach (var (effect, _, source) in Characteristics.StaticEffects(State))
            if (effect is ChooseBlocks { Duration: null } standing
                && Resolver.Players(standing.Chooser, EffectContext.Snapshot(State, source.Controller, source.Id)) is { Count: > 0 } named)
                return named[0];
        return defender;
    }

    /// <summary>A BlockChoice's way: blocks by piles of the defender's creatures, each assigned to an attacker at random.</summary>
    public const string RandomPiles = "RandomPiles";

    /// <summary>
    /// The blocks "instead of declaring blockers": <paramref name="defender"/> divides any number of their creatures into as many piles
    /// as there are attackers (each pile chosen from what's left; piles can be empty), the piles go to different attackers at random,
    /// and each creature in a pile blocks its attacker where it legally can. (A creature able to block more than one attacker goes in
    /// one pile.)
    /// </summary>
    ImmutableList<(ObjectId, ObjectId)> PileBlocks(PlayerId defender, List<GameObject> attackers, List<GameObject> blockers, List<(ObjectId Blocker, ObjectId Attacker)> legal)
    {
        if (attackers.Count == 0)
            return [];
        var left = blockers.Select(x => TargetRef.Of(x.Id)).ToImmutableList();
        List<ImmutableList<TargetRef>> piles = [];
        for (var pile = 1; pile <= attackers.Count; pile++)
        {
            var open = left;
            var chosen = open.Count == 0 ? [] : Decide(new ChooseTargets(defender, $"Divide your creatures into piles: choose the creatures of pile {pile}", open, 0, open.Count)).Targets?.Where(open.Contains).Distinct().ToImmutableList() ?? [];
            piles.Add(chosen);
            left = left.Where(x => !chosen.Contains(x)).ToImmutableList();
        }
        // Each pile to a different attacker, at random.
        var order = attackers.Select(x => x.Id).ToList();
        for (var i = order.Count - 1; i > 0; i--)
        {
            var j = Rng.Next(i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }
        var blocks = ImmutableList.CreateBuilder<(ObjectId, ObjectId)>();
        for (var i = 0; i < piles.Count; i++)
            foreach (var member in piles[i].Where(x => x.Object is not null))
                if (legal.Contains((member.Object.Value, order[i])))
                    blocks.Add((member.Object.Value, order[i]));
        return blocks.ToImmutable();
    }

    /// <summary>The defending player's creatures that may block, and what each of them could block by itself.</summary>
    (List<GameObject> Attackers, List<GameObject> Blockers, List<(ObjectId Blocker, ObjectId Attacker)> Legal) BlocksOffered(PlayerId defender)
    {
        var attackers = State.Battlefield.Where(x => x.Attacking).ToList();
        var blockers = State.Battlefield.Where(x => x.Controller == defender && Characteristics.Of(State, x) is { IsCreature: true } able && (!x.Tapped || able.Cant("BlockTapped"))).ToList();

        List<(ObjectId Blocker, ObjectId Attacker)> legal = [];
        foreach (var blocker in blockers)
        {
            var blockerTraits = Characteristics.Of(State, blocker);
            foreach (var attacker in attackers)
            {
                var attackerTraits = Characteristics.Of(State, attacker);
                if (CanBlock(blockerTraits, attackerTraits, blocker, attacker) && RulesAllowBlock(blockerTraits, blocker, attackerTraits, attacker))
                    legal.Add((blocker.Id, attacker.Id));
            }
        }

        if (legal.Count > 0 && CombatTaxes("Block").Concat(CombatTaxes("BeBlocked")).Any())
            legal.RemoveAll(x => !TaxPayable(x.Blocker, defender, null, x.Attacker));
        // Menace: an attacker only one creature could block can't be blocked at all, so blocking it isn't offered (a lone
        // Shard Phoenix offered against Sawblade Skinripper, then dropped).
        foreach (var attacker in attackers.Where(a => Characteristics.Of(State, a).HasKeyword("Menace")))
            if (legal.Count(x => x.Attacker == attacker.Id) < 2)
                legal.RemoveAll(x => x.Attacker == attacker.Id);
        // "This creature can't attack or block alone" (Toby's Beast): with no other creature able to block, its blocks aren't offered either.
        if (legal.Select(x => x.Blocker).Distinct().ToList() is [var lone] && CantAlone("Block", lone))
            legal.Clear();
        return (attackers, blockers, legal);
    }

    /// <summary>
    /// Which of these blocks, declared together, wouldn't stand: a lone blocker for a creature with menace, more blockers than may block, one that gives way
    /// to a block a rule asks for. A blockers decision answered with them drops them without a word: whoever asks a person can tell them first.
    /// </summary>
    public ImmutableList<(ObjectId Blocker, ObjectId Attacker)> BlocksRefused(IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> blocks)
    {
        var (attackers, blockers, legal) = BlocksOffered(_defender);
        var stand = BlocksStanding(_defender, attackers, blockers, legal, blocks);
        return blocks.Where(x => !stand.Contains(x)).Distinct().ToImmutableList();
    }

    void DeclareBlockers()
    {
        var defender = _defender;
        var (attackers, blockers, legal) = BlocksOffered(defender);
        if (attackers.Count == 0)
            return;
        if (legal.Count == 0)
        {
            Emit(new BlockersDeclared(defender, ImmutableList<(ObjectId, ObjectId)>.Empty));
            return;
        }

        // "Instead of declaring blockers, each defending player … divides them into piles … assigned at random" (Camouflage).
        var response = State.BlockChoices?.Any(x => x.Turn == State.Turn && x.How == RandomPiles && x.Chooser == defender) == true
            ? new DecisionResponse(Blocks: PileBlocks(defender, attackers, blockers, legal))
            : Decide(new ChooseBlockers(BlockChooser(defender), legal.ToImmutableList()));
        var chosen = BlocksStanding(defender, attackers, blockers, legal, response.Blocks);

        // "Can't block … unless you pay {1}", "can't be blocked unless defending player pays {3} for each creature blocking it".
        chosen = AfterBlockTaxes(chosen, defender);

        // Banding: a creature blocking any member of a band blocks all of them.
        foreach (var band in State.BandList)
            foreach (var blocker in chosen.Where(x => band.Contains(x.Attacker)).Select(x => x.Blocker).Distinct().ToList())
                foreach (var member in band)
                    if (!chosen.Contains((blocker, member)) && State.Object(member) is { Attacking: true })
                        chosen.Add((blocker, member));

        // Declared even when nothing blocks: "whenever this creature attacks and isn't blocked" triggers then.
        Emit(new BlockersDeclared(defender, chosen.ToImmutableList()));
    }

    /// <summary>The blocks that stand of those declared: what the rules forbid left out, what they require put in.</summary>
    List<(ObjectId Blocker, ObjectId Attacker)> BlocksStanding(PlayerId defender, List<GameObject> attackers, List<GameObject> blockers, List<(ObjectId Blocker, ObjectId Attacker)> legal,
        IReadOnlyList<(ObjectId Blocker, ObjectId Attacker)> blocks)
    {
        // A creature blocks one attacker, or more where it "can block an additional creature" or "any number of creatures".
        var chosen = (blocks ?? [])
            .Where(legal.Contains)
            .Distinct()
            .GroupBy(x => x.Blocker)
            .SelectMany(x => x.Take(BlocksAllowed(State.Object(x.Key))))
            .ToList();

        // Required blocks: "target creature blocks this creature this turn if able", "all walls able to block this creature
        // do so", and "must be blocked if able", met where a legal block allows and the blocker isn't blocking already.
        var required = State.BlockRequirementList.SelectMany(x => x.All is { } every
            ? blockers.Where(b => Filters.Matches(State, every, b, defender, null)).Select(b => (Blocker: (ObjectId?)b.Id, x.Attacker))
            : [(x.Blocker, x.Attacker)]).ToList();
        List<(ObjectId Attacker, List<ObjectId> Among)> byOneOf = [];
        foreach (var (effect, objects, source) in Characteristics.StaticEffects(State))
            if (effect is MustBlock { Duration: null } must)
            {
                var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
                // With no attacker named ("creatures your opponents control block each combat if able"), any it can.
                var targets = must.Attacker is null ? attackers.Select(x => x.Id).ToImmutableList() : must.Attacker is Self ? [source.Id] : Resolver.Objects(must.Attacker, ctx);
                var told = blockers.Where(x => Characteristics.Covers(State, objects, source, x)).Select(x => x.Id).ToList();
                // "Must be blocked by an Eldrazi if able" (Slayer's Cleaver): one of them, whichever.
                if (must is { Blockers: ObjectSelector { Quantifier: Quantifier.Any }, Attacker: not null })
                    byOneOf.AddRange(targets.Select(x => (x, told)));
                else
                    foreach (var blocker in told)
                        foreach (var attacker in targets)
                            required.Add((blocker, attacker));
            }
            // "This creature must be blocked if able": a standing requirement on the attackers it covers.
            else if (effect is MustBeBlocked { Duration: null })
                foreach (var attacker in attackers.Where(x => Characteristics.Covers(State, objects, source, x)))
                    required.Add((null, attacker.Id));
        // As many requirements obeyed as can be (509.1c): a creature told to block an attacker blocks it, as many of those
        // attackers as it may block ("it blocks each attacking creature this turn if able" with "can block any number"), and
        // a block the defender chose for it that obeys none of its requirements gives way to one that does.
        foreach (var named in required.Where(x => x.Blocker is not null).GroupBy(x => x.Blocker.Value))
        {
            var blocker = named.Key;
            var asked = named.Select(x => x.Attacker).Distinct().Where(attacker => legal.Contains((blocker, attacker))).ToList();
            var allowed = BlocksAllowed(State.Object(blocker));
            foreach (var attacker in asked)
            {
                if (chosen.Contains((blocker, attacker)))
                    continue;
                var mine = chosen.Where(x => x.Blocker == blocker).ToList();
                if (mine.Count >= allowed)
                {
                    var unasked = mine.Where(x => !asked.Contains(x.Attacker)).ToList();
                    if (unasked.Count == 0)
                        break;
                    chosen.Remove(unasked[^1]);
                }
                chosen.Add((blocker, attacker));
            }
        }
        // (By one of several: one with a block to spare, else one whose block nothing asks for, which gives way.)
        foreach (var (attacker, among) in byOneOf)
        {
            var able = among.Where(x => legal.Contains((x, attacker))).ToList();
            if (able.Count == 0 || able.Any(x => chosen.Contains((x, attacker))))
                continue;
            bool Asked((ObjectId Blocker, ObjectId Attacker) block) => required.Contains((block.Blocker, block.Attacker)) || byOneOf.Any(x => x.Attacker == block.Attacker && x.Among.Contains(block.Blocker));
            if (able.Where(x => chosen.Count(y => y.Blocker == x) < BlocksAllowed(State.Object(x))).Select(x => (ObjectId?)x).FirstOrDefault() is { } spare)
                chosen.Add((spare, attacker));
            else if (chosen.Where(x => able.Contains(x.Blocker) && !Asked(x)).Select(x => ((ObjectId Blocker, ObjectId Attacker)?)x).FirstOrDefault() is { } gives)
            {
                chosen.Remove(gives);
                chosen.Add((gives.Blocker, attacker));
            }
        }
        // "Must be blocked if able": by any creature not blocking already.
        foreach (var (mustBlock, attacker) in required)
            if (mustBlock is null && chosen.All(x => x.Attacker != attacker) && legal.FirstOrDefault(x => x.Attacker == attacker && chosen.All(y => y.Blocker != x.Blocker)) is { Blocker.Value: > 0 } any)
                chosen.Add(any);

        // "Must be blocked by two or more creatures if able": others not blocking already join, as many as are wanted and there are.
        foreach (var (effect, objects, source) in Characteristics.StaticEffects(State))
            if (effect is MustBeBlocked { Duration: null, ByAtLeast: { } wanted })
                foreach (var attacker in attackers.Where(x => Characteristics.Covers(State, objects, source, x)))
                    while (chosen.Count(x => x.Attacker == attacker.Id) < wanted
                        && legal.FirstOrDefault(x => x.Attacker == attacker.Id && chosen.All(y => y.Blocker != x.Blocker)) is { Blocker.Value: > 0 } another)
                        chosen.Add(another);

        // Creatures that block each combat if able do.
        foreach (var blocker in blockers)
            if ((Characteristics.Of(State, blocker).Cant("MustBlock") || State.LifeGainBanList.Any(x => x.Action == MustBlockRule && x.Players.Contains(blocker.Controller))) && chosen.All(x => x.Blocker != blocker.Id) && legal.FirstOrDefault(x => x.Blocker == blocker.Id) is { Blocker.Value: > 0 } forced)
                chosen.Add(forced);

        // "No more than two creatures can block each combat."
        if (CombatantLimitFor("Block", defender) is { } mostBlockers)
        {
            var allowed = chosen.Select(x => x.Blocker).Distinct().Take(Math.Max(0, mostBlockers)).ToHashSet();
            chosen.RemoveAll(x => !allowed.Contains(x.Blocker));
        }

        // "Can't be blocked except by three or more creatures", "can't be blocked by more than one creature".
        foreach (var attacker in attackers)
            foreach (var rule in Characteristics.Of(State, attacker).Rules.Where(r => r.Cant == "BeBlocked" && !r.LimitsWhich && RuleHolds(r, attacker.Id)))
            {
                var (least, most) = rule.BlockerCount;
                // "Can't be blocked unless all creatures defending player controls block it": except by as many as they control.
                if (rule.By is ObjectSelector { Count: CountOf all })
                    least = Quantities.Evaluate(all, new EffectContext(this, rule.Controller, rule.Source, new Dictionary<IrNode, ImmutableList<TargetRef>>(ReferenceEqualityComparer.Instance))) ?? 0;
                var count = chosen.Count(x => x.Attacker == attacker.Id);
                if (count > 0 && count < least)
                    chosen.RemoveAll(x => x.Attacker == attacker.Id);
                else if (count > most)
                    chosen.RemoveAll(x => x.Attacker == attacker.Id && chosen.Where(y => y.Attacker == attacker.Id).Skip(most).Contains(x));
            }

        SettleBlockers(chosen, defender);

        // Menace: an attacker blocked by exactly one creature isn't blocked.
        foreach (var attacker in attackers)
            if (Characteristics.Of(State, attacker).HasKeyword("Menace") && chosen.Count(x => x.Attacker == attacker.Id) == 1)
                chosen.RemoveAll(x => x.Attacker == attacker.Id);

        // "Can't block alone": the only creature left blocking, however many it blocks.
        if (chosen.Select(x => x.Blocker).Distinct().ToList() is [var single] && CantAlone("Block", single))
            chosen.Clear();
        return chosen;
    }

    /// <summary>
    /// The blocks as declared together: a creature that "can't block unless a creature with greater power also blocks" or "unless
    /// at least two other creatures block" doesn't unless the others declared meet its requirement; judged against the blocks
    /// provisionally declared, again after each change, until nothing changes.
    /// </summary>
    void SettleBlockers(List<(ObjectId Blocker, ObjectId Attacker)> chosen, PlayerId defender)
    {
        var rounds = chosen.Count + 1;
        for (var round = 0; round < rounds; round++)
        {
            var among = Reducer.Apply(State, new BlockersDeclared(defender, chosen.ToImmutableList()));
            var leaving = chosen.Select(x => x.Blocker).Distinct()
                .Where(id => among.Object(id) is { } blocker && Characteristics.Of(among, blocker).Rules.Any(r => r.Cant == "Block" && r.Modifiers is not { Count: > 0 } && r.By is null && AboutThisCombat(r.If) && RuleHolds(r, id, among)))
                .ToList();
            if (leaving.Count == 0)
                break;
            chosen.RemoveAll(x => leaving.Contains(x.Blocker));
        }
    }

    /// <summary>How many attackers a creature may block: one, "an additional creature" two, "any number of creatures" all.</summary>
    int BlocksAllowed(GameObject blocker)
    {
        if (blocker is null)
            return 1;
        var traits = Characteristics.Of(State, blocker);
        return traits.Cant("BlockAny") ? int.MaxValue : 1 + traits.ExtraBlocks;
    }

    /// <summary>
    /// Whether a conditional "can't attack" rule keeps the creature from attacking <paramref name="at"/>, or, with none named,
    /// from attacking anything there is to attack ("creatures can't attack you" leaves it the planeswalkers). Judged on the
    /// state as it is, where a rule about the other attackers ("unless a creature with greater power also attacks") waits for
    /// the attackers to be declared, or on the attackers provisionally declared (<paramref name="among"/>), where every rule is judged.
    /// </summary>
    bool AttackForbidden(Characteristics traits, ObjectId creature, GameState among = null, TargetRef? at = null) =>
        (at is { } one ? [one] : AttackTargets()).All(target =>
            (target.IsPlayer && Barred(target.Player.Value, "BeAttackedUnlessActiveLastTurn") && !WasActiveOnLastTurn(target.Player.Value))
            || traits.Rules.Any(r => r.Cant == "Attack" && r.Modifiers is not { Count: > 0 }
                // "Creatures they control can't attack Jaces you control this turn": the permanents named, and nothing else.
                // ("… can't attack you or block creatures you control" (Storm, Windrider): those creatures are what it can't block.)
                && (r.By is null || r.Recipient is not null || target.Object is { } attacked && (among ?? State).Object(attacked) is { } named && RuleNames(among ?? State, r, named))
                && (r.Recipient == "APlayerItAttackedThisTurn" ? AttackedThisTurn(creature, target) : RecipientCovers(r.Recipient, r.Controller, target, among ?? State, State.Object(creature)?.Owner))
                && (among is not null || !AboutThisCombat(r.If))
                && RuleHolds(r, creature, among)));

    /// <summary>"Can't attack a player it has already attacked this turn": whether <paramref name="creature"/> was declared attacking <paramref name="target"/>, a player, earlier this turn (the real state's, never a provisional declaration).</summary>
    bool AttackedThisTurn(ObjectId creature, TargetRef target) =>
        target.IsPlayer && State.ThisTurnEventList.OfType<AttackersDeclared>().Any(x => x.Targets?.GetValueOrDefault(creature) is { IsPlayer: true } at && at.Player == target.Player);

    bool WasActiveOnLastTurn(PlayerId player) =>
        State.LastTurnEventsOf(player).Any(e =>
            e is SpellCast sc && sc.Item.Controller == player
            || e is ZoneMoved { To: Zone.Battlefield } zm && zm.Controller == player && (State.Object(zm.Object) ?? State.LastKnownOf(zm.Object)) is { IsToken: false });

    /// <summary>
    /// Whether "can't attack you", "… you or planeswalkers you control" (a rule's or a tax's recipient, its controller's
    /// side) covers an attack on <paramref name="target"/>: the player themself, or their planeswalker too; with no
    /// recipient, any attack; "a player", an attack on a player.
    /// </summary>
    static bool RecipientCovers(string recipient, PlayerId controller, TargetRef target, GameState state, PlayerId? owner = null) =>
        recipient switch
        {
            null => true,
            "You" => target.Player == controller,
            "YouOrYourPlaneswalkers" => target.Player == controller
                || target.Object is { } id && state.Object(id) is { } walker && walker.Controller == controller && Characteristics.Of(state, walker).Types.Contains("Planeswalker"),
            "YourPlaneswalkers" => target.Object is { } pid && state.Object(pid) is { } yours && yours.Controller == controller && Characteristics.Of(state, yours).Types.Contains("Planeswalker"),
            // "Can't attack its owner", "… or planeswalkers its owner controls": the attacking creature's owner, whoever controls it.
            "ItsOwner" => owner is { } own && target.Player == own,
            "ItsOwnerOrTheirPlaneswalkers" => owner is { } owns && (target.Player == owns
                || target.Object is { } wid && state.Object(wid) is { } theirs && theirs.Controller == owns && Characteristics.Of(state, theirs).Types.Contains("Planeswalker")),
            "APlayer" => target.IsPlayer,
            _ => false,
        };

    /// <summary>What the battle's protector was chosen as: a <see cref="GameObject.Chosen"/> kind holding the player's number.</summary>
    public const string Protector = "Protector";

    /// <summary>A battle's protector (310.8), as chosen when it entered; null where none was.</summary>
    public static PlayerId? ProtectorOf(GameObject battle) =>
        int.TryParse(battle?.Chosen(Protector), out var number) ? new PlayerId(number) : null;

    /// <summary>
    /// The defending player (506.2) for an attack by <paramref name="attacker"/>'s controller: their first opponent, the one
    /// player attacks this combat are against (the active player's, as combat declares them).
    /// </summary>
    public static PlayerId? DefendingPlayerOf(GameState state, GameObject attacker = null) =>
        state.OpponentsOf(attacker?.Controller ?? state.ActivePlayer).Select(p => (PlayerId?)p).FirstOrDefault();

    /// <summary>
    /// Whether <paramref name="permanent"/> may be attacked with <paramref name="defender"/> defending: a planeswalker they
    /// control (only an opponent's can be attacked, 506.1), or a battle they protect (its protector defends it, and the
    /// attacking player isn't its protector, 310.8).
    /// </summary>
    public static bool Attackable(GameState state, GameObject permanent, PlayerId? defender)
    {
        if (permanent is not { Zone: Zone.Battlefield, PhasedOut: false } || defender is not { } player)
            return false;
        var traits = Characteristics.Of(state, permanent);
        // "As long as it's attached to a creature, the Aetherspark can't be attacked."
        if (traits.Cant("BeAttacked"))
            return false;
        var types = traits.Types;
        return types.Contains("Planeswalker") && permanent.Controller == player
            || types.Contains("Battle") && ProtectorOf(permanent) == player;
    }

    /// <summary>
    /// What <paramref name="attacker"/> attacks (508.1b): a player, a planeswalker or a battle; the defending player for one
    /// put onto the battlefield attacking without one named. Null for a creature not attacking, and for one attacking a
    /// planeswalker or battle that has been removed from combat (it left the battlefield, changed controller, or stopped
    /// being one): it goes on attacking, but attacks nothing and deals no combat damage (506.4c).
    /// </summary>
    public static TargetRef? AttackTargetOf(GameState state, GameObject attacker)
    {
        if (attacker is not { Attacking: true })
            return null;
        if (attacker.AttackTarget is not { } target)
            return DefendingPlayerOf(state, attacker) is { } defender ? TargetRef.Of(defender) : null;
        if (target.IsPlayer)
            return target;
        return target.Object is { } id && Attackable(state, state.Object(id), DefendingPlayerOf(state, attacker)) ? target : null;
    }

    /// <summary>What may be attacked this combat: the defending player, then the planeswalkers they control and the battles they protect.</summary>
    ImmutableList<TargetRef> AttackTargets(PlayerId? of = null) =>
        [TargetRef.Of(of ?? _defender), .. State.Battlefield.Where(x => Attackable(State, x, of ?? _defender)).Select(x => TargetRef.Of(x.Id))];

    /// <summary>"Reselect which player or permanent target attacking creature is attacking": any of what may be attacked this combat, what it attacks now among them.</summary>
    internal void ReselectAttack(ObjectId id, PlayerId chooser)
    {
        if (State.Object(id) is not { Zone: Zone.Battlefield, Attacking: true } attacker)
            return;
        var targets = AttackTargets();
        if (targets.Count > 1 && Decide(new ChooseTargets(chooser, $"Choose what {attacker.Card.Name} attacks", targets, 1, 1)).Targets is [var chosen, ..] && targets.Contains(chosen))
            Emit(new AttackReselected(id, chosen));
    }

    /// <summary>
    /// A creature that enters attacking: its controller chooses which player, planeswalker or battle it attacks (508.4), unless what
    /// puts it there says "attacking that player".
    /// </summary>
    internal void EnterAttacking(ObjectId id)
    {
        TargetRef? at = null;
        if (IsCombatStep(State.Step) && State.Object(id) is { Zone: Zone.Battlefield } entered && entered.Controller == State.ActivePlayer
            && DefendingPlayerOf(State, entered) is { } defender && AttackTargets(defender) is { Count: > 1 } targets
            && !(State.Stack.FirstOrDefault(x => x.Id == _resolvingItem) is { Source: { } from } && (State.Object(from) ?? State.LastKnownOf(from)) is { Card.AttacksThatPlayer: true })
            && Decide(new ChooseTargets(entered.Controller, $"Choose what {entered.Card.Name} attacks", targets, 1, 1)).Targets is [var chosen, ..] && targets.Contains(chosen) && !chosen.IsPlayer)
            at = chosen;
        Emit(new EnteredAttacking(id, at));
    }

    /// <summary>
    /// Puts a creature already on the battlefield into the attack under way: the defending player's attacker, or with a
    /// <paramref name="chooser"/>, attacking what they choose among the player and planeswalkers now being attacked.
    /// Only the attacking player's creatures can be attacking (508.4), and only while there is a combat.
    /// </summary>
    internal void JoinAttack(ObjectId id, PlayerId? chooser)
    {
        if (!IsCombatStep(State.Step) || State.Object(id) is not { Zone: Zone.Battlefield } joining || joining.Controller != State.ActivePlayer
            || !Characteristics.Of(State, joining).IsCreature)
            return;
        var attacked = State.Battlefield.Where(x => x.Attacking && x.Id != id).Select(x => x.AttackTarget ?? TargetRef.Of(_defender)).Distinct().ToImmutableList();
        var target = chooser is { } picks && attacked.Count > 1
            && Decide(new ChooseTargets(picks, $"Choose what {joining.Card.Name} attacks", attacked, 1, 1)).Targets is [var chosen, ..] && attacked.Contains(chosen) ? chosen
            : chooser is not null && attacked is [var only, ..] ? only : TargetRef.Of(_defender);
        Emit(new EnteredAttacking(id, target));
    }

    /// <summary>What a creature that joins the attack without being told what attacks: the defending player, or where it can't, the first thing it may attack.</summary>
    TargetRef DefaultAttack(ObjectId id, ImmutableList<(ObjectId Attacker, TargetRef At)> legal) =>
        MustAttack(id, legal) is { } named && named != default ? named
        : legal.Contains((id, TargetRef.Of(_defender))) ? TargetRef.Of(_defender)
        : legal.FirstOrDefault(x => x.Attacker == id) is { At: var first } && first != default ? first : TargetRef.Of(_defender);

    /// <summary>The combat rule a creature told to attack a planeswalker carries: "attacks Gideon during its controller's next turn if able", the planeswalker being the rule's source.</summary>
    public const string MustAttackSource = "MustAttackSource";

    /// <summary>The combat rule a creature told to attack a player carries: "target creature an opponent controls attacks you this turn if able", the player being the rule's controller.</summary>
    public const string MustAttackController = "MustAttackController";

    /// <summary>The restriction on a creature told to attack a player, whichever: "up to one target creature attacks a player each combat if able" (Nahiri, the Unforgiving).</summary>
    public const string MustAttackAPlayer = "MustAttackAPlayer";

    /// <summary>A player's rule for a time that every creature they control attacks if able: "MustAttack", or with a planeswalker's id and incarnation, "MustAttack:12:3", that it attacks that one.</summary>
    public const string MustAttackRule = "MustAttack";

    /// <summary>A player's rule for a time that every creature they control blocks if able.</summary>
    public const string MustBlockRule = "MustBlock";

    /// <summary>
    /// What a creature must attack if able (508.1d): null where nothing asks it to; an empty <see cref="TargetRef"/> where
    /// it must attack, whatever it attacks ("attacks each combat if able"); a planeswalker where it must attack that one
    /// ("creatures that player controls attack {this} if able", "attacks Gideon … if able"), while that one is there to be
    /// attacked by it; a player where it must attack them ("attacks you this turn if able").
    /// </summary>
    TargetRef? MustAttack(ObjectId id, ImmutableList<(ObjectId Attacker, TargetRef At)> legal)
    {
        if (State.Object(id) is not { } creature)
            return null;
        var traits = Characteristics.Of(State, creature);
        foreach (var rule in traits.Rules.Where(r => r.Cant == MustAttackSource))
            if (legal.Contains((id, TargetRef.Of(rule.Source))))
                return TargetRef.Of(rule.Source);
        foreach (var rule in traits.Rules.Where(r => r.Cant == MustAttackController))
            if (legal.Contains((id, TargetRef.Of(rule.Controller))))
                return TargetRef.Of(rule.Controller);
        if (traits.Cant(MustAttackAPlayer) && legal.FirstOrDefault(x => x.Attacker == id && x.At.IsPlayer) is { At: { IsPlayer: true } anyone })
            return anyone;
        var rules = State.LifeGainBanList.Where(x => x.Players.Contains(creature.Controller) && x.Action is { } action && action.StartsWith(MustAttackRule, StringComparison.Ordinal)).ToList();
        foreach (var rule in rules)
            if (rule.Action.Split(':') is [_, var number, var incarnation] && int.TryParse(number, out var walker) && State.Object(new ObjectId(walker)) is { } named
                && named.ZoneChangeCount.ToString() == incarnation && legal.Contains((id, TargetRef.Of(named.Id))))
                return TargetRef.Of(named.Id);
        return traits.Cant("MustAttack") || rules.Any(x => x.Action == MustAttackRule) ? default(TargetRef) : null;
    }

    /// <summary>"If that creature had to attack this combat": something requires it to attack, whatever it attacks.</summary>
    internal static bool HadToAttack(GameState state, ObjectId id) =>
        (state.Object(id) ?? state.LastKnownOf(id)) is { } creature && Characteristics.Of(state, creature) is var traits
        && (traits.Cant("MustAttack") || traits.Cant(MustAttackAPlayer) || traits.Rules.Any(r => r.Cant == MustAttackController && r.Controller != creature.Controller || r.Cant == MustAttackSource && state.Object(r.Source) is { Zone: Zone.Battlefield })
            || state.LifeGainBanList.Any(x => x.Players.Contains(creature.Controller) && x.Action?.StartsWith(MustAttackRule, StringComparison.Ordinal) == true));

    /// <summary>Whether <paramref name="id"/> attacked in the last combat of its controller's before this one.</summary>
    internal bool AttackedLastCombat(ObjectId id) => _attackedBefore.Contains(id);

    /// <summary>Whether a condition reads the attackers declared this combat ("unless at least two other creatures attack").</summary>
    /// <summary>
    /// The combat limits on a permanent as the game stands, for a screen to mark on it: "Attack" or "Block" when it can't (a
    /// standing restriction, or a rule of its own whose condition holds now, as Patchwork Beastie's without delirium), and
    /// "BeBlocked" when it can't be blocked. Rules about whom it may attack or block, or about the attackers of this combat,
    /// aren't judged here.
    /// </summary>
    public static IReadOnlyList<string> CombatLimitsOf(GameState state, GameObject obj, Characteristics traits)
    {
        var limits = new List<string>();
        if (!traits.IsCreature)
            return limits;
        foreach (var action in (string[])["Attack", "Block", "BeBlocked"])
            if (traits.Cant(action) || traits.Rules.Any(r => r.Cant == action && r.Modifiers is not { Count: > 0 } && r.By is null && r.Recipient is null && !AboutThisCombat(r.If) && Holds(r)))
                limits.Add(action);
        return limits;

        bool Holds(CombatRule rule) =>
            rule.If is null || Conditions.Evaluate(rule.If, EffectContext.Snapshot(state, rule.Controller, rule.Source) with { Subject = TargetRef.Of(obj.Id), Last = [TargetRef.Of(obj.Id)] }) == true;
    }

    static bool AboutThisCombat(Condition condition) =>
        condition is not null && MTGRulesIR.Lowering.NodeWalker.Nodes(condition).OfType<Happened>().Any(x => x.Span == "ThisCombat");

    /// <summary>
    /// The attackers as declared together: a creature that "can't attack unless a creature with greater power also attacks"
    /// or "unless at least two other creatures attack" stays home unless the others declared meet its requirement, and one
    /// that attacks "if a creature you control attacks" or "if this creature attacks, all creatures you control" joins; judged
    /// against the set provisionally declared, again after each change, until nothing changes (or once per candidate).
    /// </summary>
    /// <summary>"This creature can't attack alone", "… can't block alone".</summary>
    bool CantAlone(string verb, ObjectId id) =>
        Characteristics.Of(State, State.Object(id)).Rules.Any(r => r.Cant == verb && r.Modifiers?.Contains("Alone") == true && RuleHolds(r, id));

    /// <summary>"This creature can only attack alone."</summary>
    bool AttacksOnlyAlone(ObjectId id) =>
        Characteristics.Of(State, State.Object(id)).Rules.Any(r => r.Cant == "Attack" && r.Modifiers?.Contains("OnlyAlone") == true && RuleHolds(r, id));

    /// <summary>
    /// "Each opponent must attack you or a planeswalker you control with at least one creature each combat if able": a
    /// requirement on how many of the creatures it names attack, not on which. Where the declaration falls short, the
    /// attacking player picks the rest among those that can attack without a cost to pay (paying to attack is never
    /// required, 508.1d), and a creature that can't attack alone isn't picked to attack by itself. Attacking "you" is
    /// attacking the rule's controller, so the rule asks nothing while another player is the one attacked.
    /// </summary>
    ImmutableList<ObjectId> WithAttackMinimums(ImmutableList<ObjectId> attackers, ImmutableList<ObjectId> candidates, PlayerId active, Dictionary<ObjectId, TargetRef> targets,
        ImmutableList<(ObjectId Attacker, TargetRef At)> legal)
    {
        foreach (var (effect, source) in Characteristics.ActiveStatics(State).ToList())
        {
            if (effect is not MustCombat { Objects: ObjectSelector { Quantifier: Quantifier.Count } counted, Period: null or "EachCombat" } must || !must.Actions.Contains("Attack") || source.Controller != _defender)
                continue;
            var ctx = EffectContext.Snapshot(State, source.Controller, source.Id);
            var least = Quantities.Evaluate(counted.Count is Bound { Value: var bound } ? bound : counted.Count, ctx) ?? 1;
            bool Named(ObjectId id) => State.Object(id) is { } creature && Filters.Matches(State, counted.Filter, creature, source.Controller, source.Id, counted.Other ? source.Id : null, ctx: ctx);
            // "Attack you or a planeswalker you control": a creature attacking a battle doesn't count.
            bool AtYou(TargetRef at) => RecipientCovers("YouOrYourPlaneswalkers", source.Controller, at, State);
            var shortBy = least - attackers.Count(id => Named(id) && AtYou(targets.TryGetValue(id, out var at) ? at : DefaultAttack(id, legal)));
            if (shortBy <= 0)
                continue;
            var taxes = CombatTaxes("Attack").ToList();
            var eligible = candidates.Where(id => (!attackers.Contains(id) || targets.TryGetValue(id, out var elsewhere) && !AtYou(elsewhere)) && Named(id)
                && legal.Contains((id, TargetRef.Of(source.Controller))) && !taxes.Any(t => Taxed(t.Restriction, t.Source, State.Object(id), attacking: true, at: TargetRef.Of(source.Controller)))).ToList();
            if (attackers.Count == 0 && shortBy == 1)
                eligible.RemoveAll(id => Characteristics.Of(State, State.Object(id)).Rules.Any(r => r.Cant == "Attack" && r.Modifiers?.Contains("Alone") == true && RuleHolds(r, id)));
            var take = Math.Min(shortBy, eligible.Count);
            if (take == 0)
                continue;
            var picked = take == eligible.Count ? eligible
                : (Decide(new ChooseTargets(active, $"{source.Card.Name}: choose {take} more creature(s) to attack with", eligible.Select(TargetRef.Of).ToImmutableList(), take, take)).Targets ?? [])
                    .Where(x => x.IsObject && eligible.Contains(x.Object.Value)).Select(x => x.Object.Value).Distinct().Take(take).ToList();
            if (picked.Count < take)
                picked.AddRange(eligible.Except(picked).Take(take - picked.Count));
            foreach (var id in picked)
                targets[id] = TargetRef.Of(source.Controller);
            attackers = attackers.AddRange(picked.Where(id => !attackers.Contains(id)));
        }
        return attackers;
    }

    ImmutableList<ObjectId> SettleAttackers(ImmutableList<ObjectId> attackers, ImmutableList<ObjectId> candidates, PlayerId active, Dictionary<ObjectId, TargetRef> targets,
        ImmutableList<(ObjectId Attacker, TargetRef At)> legal)
    {
        TargetRef At(ObjectId id) => targets.TryGetValue(id, out var at) ? at : DefaultAttack(id, legal);
        for (var round = 0; round <= candidates.Count; round++)
        {
            var among = Reducer.Apply(State, new AttackersDeclared(active, attackers, attackers.ToImmutableDictionary(id => id, At)));
            var joining = candidates.Where(id => !attackers.Contains(id) && Characteristics.Of(among, among.Object(id)) is var told && (told.Cant("MustAttack") || told.Cant(MustAttackAPlayer) && legal.Any(x => x.Attacker == id && x.At.IsPlayer))).ToList();
            var leaving = attackers.Where(id => AttackForbidden(Characteristics.Of(among, among.Object(id)), id, among, At(id))).ToList();
            if (joining.Count == 0 && leaving.Count == 0)
                break;
            attackers = attackers.AddRange(joining).RemoveRange(leaving);
        }
        return attackers;
    }

    /// <summary>The combat rules of the blocker and the attacker: "can't block creatures with power 2 or greater", "can't be blocked by walls", conditional "can't block".</summary>
    bool RulesAllowBlock(Characteristics blockerTraits, GameObject blocker, Characteristics attackerTraits, GameObject attacker) =>
        BlockAllowed(this, State, blockerTraits, blocker, attackerTraits, attacker);

    /// <summary>
    /// Whether the rules let this creature, untapped, block that one if it attacked: everything about the two (evasion, protection, "can't be blocked by glimmers"), nothing about
    /// how many block (<see cref="FewestBlockers"/>), what else attacks or what blocking costs. For the bots, which weigh attacks before there are any.
    /// </summary>
    /// <param name="attackerTraits">The attacker as it will be, where that isn't as it is (what its attack gives it).</param>
    public static bool CouldBlock(GameState state, GameObject blocker, GameObject attacker, Characteristics blockerTraits = null, Characteristics attackerTraits = null)
    {
        (blockerTraits, attackerTraits) = (blockerTraits ?? Characteristics.Of(state, blocker), attackerTraits ?? Characteristics.Of(state, attacker));
        return CanBlock(blockerTraits, attackerTraits, blocker, attacker) && BlockAllowed(null, state, blockerTraits, blocker, attackerTraits, attacker);
    }

    static bool BlockAllowed(Game game, GameState state, Characteristics blockerTraits, GameObject blocker, Characteristics attackerTraits, GameObject attacker)
    {
        // "Creatures in each sector can be blocked this turn only by creatures in the same sector" (Space Beleren).
        if (attacker.Chosen(Sector) is { } sector && blocker.Chosen(Sector) != sector && state.PlayRestrictionList.Any(x => x.Verb == SectorBlocks))
            return false;
        // Protection: creatures with the quality can't block it.
        if (Keywords.ProtectedFrom(state, attacker, attackerTraits, blocker))
            return false;
        // Landwalk: unblockable while the defending player controls a land of the type.
        foreach (var keyword in attackerTraits.Keywords)
            if (Keywords.Landwalk(keyword) is { } landType && !attackerTraits.Cant("Landwalk") && !blockerTraits.Cant("BlockLandwalk")
                && state.Battlefield.Any(x => x.Controller == blocker.Controller && Characteristics.Of(state, x) is var land && (land.Subtypes.Contains(landType)
                    // "Legendary landwalk", "nonbasic landwalk": a land of the supertype, or a land without the basic one; "artifact landwalk": an artifact land.
                    || land.Types.Contains("Land") && (land.Supertypes.Contains(landType) || land.Types.Contains(landType) || landType == "Nonbasic" && !land.Supertypes.Contains("Basic"))
                    // "Snow swampwalk": a land of the type with the supertype ("SnowSwamp").
                    || land.Supertypes?.Any(super => landType.Length > super.Length && landType.StartsWith(super, StringComparison.Ordinal) && land.Subtypes.Contains(landType[super.Length..])) == true)))
                return false;
        // "Can block Dragons as though it had reach": only the fliers the rule names.
        if (attackerTraits.HasKeyword("Flying") && !blockerTraits.HasKeyword("Flying") && !blockerTraits.HasKeyword("Reach")
            && !blockerTraits.Rules.Any(r => r.Cant == Characteristics.BlockAsThoughReach && (r.By is null || RuleNames(state, r, attacker))))
            return false;
        // "Can block only creatures with flying."
        foreach (var rule in blockerTraits.Rules.Where(r => r.Cant == "BlockOnly"))
            if (!RuleNames(state, rule, attacker))
                return false;
        // A rule about the other blockers ("unless a creature with greater power also blocks") waits for the blocks to be declared (SettleBlockers).
        foreach (var rule in blockerTraits.Rules.Where(r => r.Cant == "Block" && r.Modifiers is not { Count: > 0 } && !AboutThisCombat(r.If)))
            if ((rule.By is null || RuleNames(state, rule, attacker, blocker.Id)) && RuleHolds(game, state, rule, blocker.Id))
                return false;
        foreach (var rule in attackerTraits.Rules.Where(r => r.Cant == "BeBlocked" && r.Modifiers is not { Count: > 0 }))
            if ((rule.By is null || rule.LimitsWhich && RuleNames(state, rule, blocker, attacker.Id)) && RuleHolds(game, state, rule, attacker.Id))
                return false;
        // "Can't be blocked except by walls."
        foreach (var rule in attackerTraits.Rules.Where(r => r.Cant == "BeBlocked" && r.Modifiers?.Contains("Except") == true && r.LimitsWhich))
            if (!RuleNames(state, rule, blocker, attacker.Id) && RuleHolds(game, state, rule, attacker.Id))
                return false;
        return true;
    }

    /// <summary>Two creatures in combat trade their blocks (<see cref="SwapBlocks"/>), if each could take the other's.</summary>
    internal void SwapBlocks(GameObject first, GameObject second, bool attackers)
    {
        bool Could(GameObject blocker, GameObject attacker) =>
            CanBlock(Characteristics.Of(State, blocker), Characteristics.Of(State, attacker), blocker, attacker);
        if (!attackers)
        {
            var (ofFirst, ofSecond) = (first.BlockingAll.ToList(), second.BlockingAll.ToList());
            if (ofFirst.Count == 0 || ofSecond.Count == 0 || first.Id == second.Id)
                return;
            if (!ofSecond.All(a => State.Object(a) is { } x && Could(first, x)) || !ofFirst.All(a => State.Object(a) is { } x && Could(second, x)))
                return;
            Emit(new RemovedFromCombat(first.Id));
            Emit(new RemovedFromCombat(second.Id));
            foreach (var attacker in ofSecond)
                Emit(new EnteredBlocking(first.Id, attacker));
            foreach (var attacker in ofFirst)
                Emit(new EnteredBlocking(second.Id, attacker));
            return;
        }
        if (!first.Attacking || !second.Attacking || first.Id == second.Id)
            return;
        var blockers = State.Battlefield.Where(x => x.Blocks(first.Id) || x.Blocks(second.Id)).ToList();
        var ofOne = blockers.Where(x => x.Blocks(first.Id)).ToList();
        var ofOther = blockers.Where(x => x.Blocks(second.Id)).ToList();
        if (ofOne.Count == 0 || ofOther.Count == 0 || !ofOther.All(b => Could(b, first)) || !ofOne.All(b => Could(b, second)))
            return;
        foreach (var blocker in blockers.Where(x => x.Blocks(first.Id) != x.Blocks(second.Id)))
        {
            var now = blocker.BlockingAll.Select(a => a == first.Id ? second.Id : a == second.Id ? first.Id : a).ToList();
            Emit(new RemovedFromCombat(blocker.Id));
            foreach (var attacker in now)
                Emit(new EnteredBlocking(blocker.Id, attacker));
        }
    }

    static bool CanBlock(Characteristics blocker, Characteristics attacker, GameObject blockerObj, GameObject attackerObj)
    {
        if (blocker.Cant("Block") || attacker.Cant("BeBlocked"))
            return false;
        // Blocking some fliers as though it had reach is checked against the attacker in RulesAllowBlock.
        if (attacker.HasKeyword("Flying") && !blocker.HasKeyword("Flying") && !blocker.HasKeyword("Reach") && !blocker.Rules.Any(r => r.Cant == Characteristics.BlockAsThoughReach))
            return false;
        if (attacker.HasKeyword("Shadow") != blocker.HasKeyword("Shadow") && !(attacker.HasKeyword("Shadow") && blocker.Cant("BlockShadow")))
            return false;
        if (attacker.HasKeyword("Horsemanship") && !blocker.HasKeyword("Horsemanship"))
            return false;
        if (attacker.HasKeyword("Fear") && !(blocker.Colors.Contains(Color.Black) || blocker.Types.Contains("Artifact")))
            return false;
        if (attacker.HasKeyword("Intimidate") && !(blocker.Types.Contains("Artifact") || blocker.Colors.Overlaps(attacker.Colors)))
            return false;
        // Skulk: can't be blocked by creatures with greater power.
        if (attacker.HasKeyword("Skulk") && blocker.Power > attacker.Power)
            return false;
        if (attacker.HasKeyword("Unblockable") || attacker.HasKeyword("CantBeBlocked"))
            return false;
        return true;
    }

    /// <summary>
    /// The combat damage step's damage. With first strike about, the first of two combat damage steps (510.4) deals only
    /// first-strike damage and answers true: the regular damage gets a step of its own, after players have had priority
    /// (Kokusho's trigger, from dying to Glissa Sunslayer's first strike, resolved only after the rest of the damage).
    /// <paramref name="regular"/>: that second step. <paramref name="separate"/>: false where there's no turn to add a step
    /// to, and both are dealt here.
    /// </summary>
    bool CombatDamage(bool regular = false, bool separate = false)
    {
        // A face-down creature that would assign combat damage or be dealt it is turned face up first (Unmask): its real power assigns.
        Unmask(State.Battlefield.Where(x => x.FaceDown && (x.Attacking || x.Blocking is not null)).Select(x => (ObjectId?)x.Id));
        var attackers = State.Battlefield.Where(x => x.Attacking).ToList();
        if (attackers.Count == 0 && !regular)
            return false;

        bool HasFirstStrike(GameObject obj) => Characteristics.Of(State, obj).HasKeyword("FirstStrike") || Characteristics.Of(State, obj).HasKeyword("DoubleStrike");
        var anyFirstStrike = State.Battlefield.Any(x => (x.Attacking || x.Blocking is not null) && HasFirstStrike(x));

        if (anyFirstStrike && !regular)
        {
            DealCombatDamage(first: true);
            if (separate)
                return true;
            CheckStateAndTriggers();
            if (State.Over)
                return false;
        }

        if (attackers.Count > 0 || State.Battlefield.Any(x => x.Attacking))
            DealCombatDamage(first: false);
        return false;
    }

    /// <summary>
    /// What a creature assigns as combat damage: its power, or its toughness under the Doran rule; "if its power is negative,
    /// it assigns combat damage as though its power were positive": that much.
    /// </summary>
    public static int CombatDamageOf(Characteristics traits) =>
        traits.Has("AssignsDamageByToughness") ? traits.Toughness
        : traits.Power < 0 && traits.Has("AssignsDamageAsThoughPowerPositive") ? -traits.Power
        : traits.Power;

    /// <summary>"Trample over planeswalkers" (702.19e), as a keyword's name.</summary>
    public const string TrampleOverPlaneswalkers = "TrampleOverPlaneswalkers";

    /// <summary>The creatures dealt combat damage so far in this combat damage step's one simultaneous event (Game.HealedByNewDamage).</summary>
    readonly HashSet<ObjectId> _combatDamaged = [];

    /// <summary>Whether <paramref name="defender"/> assigns the combat damage of creatures attacking them (DefenderAssignsCombatDamage).</summary>
    static bool DefenderAssigns(GameState state, PlayerId defender) =>
        Characteristics.ActiveStatics(state).Any(x => x.Effect is DefenderAssignsCombatDamage assigns
            && Resolver.Players(state, assigns.Player ?? new PlayerSelector(PlayerKind.You), x.Source.Controller, x.Source.Id).Contains(defender));

    void DealCombatDamage(bool first)
    {
        _combatDamaged.Clear();
        var state = State;
        List<(ObjectId Source, TargetRef Target, int Amount)> assignments = [];
        // What each planeswalker attacked has been assigned so far this step, which "lethal damage" to it is less (510.1c-d).
        var assignedTo = new Dictionary<ObjectId, int>();

        // Combat damage to what the attacker attacks (510.1a): the player, planeswalker or battle; none where what it attacked
        // was removed from combat (506.4c). With trample over planeswalkers, damage beyond lethal to the planeswalker (its
        // loyalty) goes to its controller (702.19e); plain trample keeps it on the planeswalker or battle (702.19c).
        void ToWhatItAttacks(GameObject attacker, Characteristics traits, int amount)
        {
            if (amount <= 0 || AttackTargetOf(state, attacker) is not { } at)
                return;
            if (at.Object is { } attacked && traits.HasKeyword(TrampleOverPlaneswalkers) && state.Object(attacked) is { } walker && Characteristics.Of(state, walker).Types.Contains("Planeswalker"))
            {
                var lethal = Math.Max(0, walker.CountersOf("loyalty") - assignedTo.GetValueOrDefault(attacked));
                var toWalker = Math.Min(amount, lethal);
                if (toWalker > 0)
                    assignments.Add((attacker.Id, at, toWalker));
                assignedTo[attacked] = assignedTo.GetValueOrDefault(attacked) + toWalker;
                if (amount > toWalker)
                    assignments.Add((attacker.Id, TargetRef.Of(walker.Controller), amount - toWalker));
                return;
            }
            if (at.Object is { } other)
                assignedTo[other] = assignedTo.GetValueOrDefault(other) + amount;
            assignments.Add((attacker.Id, at, amount));
        }

        // What each is best dealt where there isn't enough for all: lethal to those that together are worth most (power and toughness,
        // the earlier ones where it's the same; nothing for one that damage doesn't destroy), and what's over to the first of the others.
        int[] MostKilled(IReadOnlyList<GameObject> among, IReadOnlyList<int> lethal, int damage)
        {
            var seen = among.Take(10).Select(x => Characteristics.Of(state, x)).ToList();
            var worth = seen.Select(x => x.HasKeyword("Indestructible") ? 0 : 1 + Math.Max(0, x.Power) + Math.Max(0, x.Toughness)).ToList();
            var (best, most) = (0, 0);
            // (Counted down, with the first creature the highest bit: of equals the one that has the earlier creatures is met first.)
            for (var set = (1 << worth.Count) - 1; set > 0; set--)
            {
                var (cost, value) = (0, 0);
                for (var i = 0; i < worth.Count; i++)
                    if ((set >> (worth.Count - 1 - i) & 1) != 0)
                        (cost, value) = (cost + lethal[i], value + worth[i]);
                if (cost <= damage && value > most)
                    (best, most) = (set, value);
            }
            var plan = among.Select((_, i) => i < worth.Count && (best >> (worth.Count - 1 - i) & 1) != 0 ? lethal[i] : 0).ToArray();
            plan[Math.Max(0, Array.IndexOf(plan, 0))] += damage - plan.Sum();
            return plan;
        }

        // A creature's combat damage among the creatures it fights, as its controller chooses (510.1c-d): asked, once for the whole
        // division, where it isn't enough to be lethal to each of them; where it is, each is dealt that much. What an agent with no
        // opinion answers kills the most it can (MostKilled). The last of them has the rest where it
        // <paramref name="keepsRest"/>; with trample it's for what the attacker attacks, and is the answer here.
        int Divided(GameObject from, Characteristics traits, IReadOnlyList<GameObject> among, int damage, bool keepsRest)
        {
            var lethal = among.Select(x => Math.Max(0, LethalThreshold(Characteristics.Of(state, x)) - x.Damage))
                .Select(x => Math.Max(1, traits.HasKeyword("Deathtouch") ? Math.Min(x, 1) : x)).ToList();
            ImmutableList<int> chosen = null;
            if (among.Count > 1 && damage < lethal.Sum())
            {
                var plan = MostKilled(among, lethal, damage);
                var asked = new DivideDamage(from.Controller, $"Divide {from.Card.Name}'s {damage} damage among {(from.Attacking ? "the creatures blocking it" : "the creatures it blocks")}",
                    from.Id, damage, among.Select((x, i) => new DamageShare(x.Id, lethal[i], plan[i])).ToImmutableList());
                chosen = asked.Divided(Decide(asked));
            }
            for (var i = 0; i < among.Count && damage > 0; i++)
            {
                var amount = chosen?[i] ?? (i == among.Count - 1 && keepsRest ? damage : Math.Min(damage, lethal[i]));
                if (amount > 0)
                    assignments.Add((from.Id, TargetRef.Of(among[i].Id), amount));
                damage -= amount;
            }
            return damage;
        }

        bool Deals(GameObject obj)
        {
            var traits = Characteristics.Of(state, obj);
            // "This creature assigns no combat damage this turn."
            if (traits.Cant("AssignCombatDamage"))
                return false;
            var firstStrike = traits.HasKeyword("FirstStrike");
            var doubleStrike = traits.HasKeyword("DoubleStrike");
            return first ? firstStrike || doubleStrike : doubleStrike || !firstStrike;
        }

        foreach (var attacker in state.Battlefield.Where(x => x.Attacking).ToList())
        {
            if (!Deals(attacker))
                continue;
            var traits = Characteristics.Of(state, attacker);
            var power = CombatDamageOf(traits);
            if (power <= 0)
                continue;
            var blockers = state.Battlefield.Where(x => x.Blocks(attacker.Id)).OrderBy(x => x.Id.Value).ToList();
            var tramples = traits.HasKeyword("Trample") || traits.HasKeyword(TrampleOverPlaneswalkers);

            // "You may assign this creature's combat damage divided as you choose among defending player and/or any number of creatures
            // they control": blocked or not, if its controller chooses to, they give each of that player's creatures what they choose
            // (blockers first) and the rest to the player.
            if (traits.Has("DividesCombatDamageAmongDefenders") && AttackTargetOf(state, attacker) is { IsPlayer: true } divided
                && Decide(new YesNo(attacker.Controller, $"Divide {attacker.Card.Name}'s {power} combat damage as you choose among {divided.Player.Value} and their creatures?")).Yes == true)
            {
                var left = power;
                foreach (var creature in blockers.Concat(state.Battlefield.Where(x => x.Controller == divided.Player.Value && Characteristics.Of(state, x).IsCreature && !blockers.Contains(x)).OrderBy(x => x.Id.Value)))
                {
                    if (left <= 0)
                        break;
                    var given = Math.Clamp(Decide(new ChooseNumber(attacker.Controller, $"Assign how much of {attacker.Card.Name}'s {left} damage to {creature.Card.Name}", 0, left)).Number, 0, left);
                    if (given > 0)
                        assignments.Add((attacker.Id, TargetRef.Of(creature.Id), given));
                    left -= given;
                }
                if (left > 0)
                    assignments.Add((attacker.Id, divided, left));
                continue;
            }

            // "You may have this creature assign its combat damage as though it weren't blocked": all of it to what it attacks, if
            // its controller has it so (each such ability is a "may" or a "can"; 510.1c).
            if (blockers.Count > 0 && (traits.Has(AsThoughUnblocked)
                    || State.PlayRestrictionList.Any(x => x.Verb == AsThoughUnblocked && x.What is ObjectSelector those && Filters.Matches(State, those.Filter, attacker, x.Controller, x.Source)))
                && Decide(new YesNo(attacker.Controller, $"Have {attacker.Card.Name} assign its combat damage as though it weren't blocked?")).Yes)
            {
                ToWhatItAttacks(attacker, traits, power);
                continue;
            }

            // "If this creature is unblocked, you may have it assign its combat damage to a creature defending player controls."
            if (blockers.Count == 0 && traits.Has("AssignsDamageToADefendingCreature") && !History.WasBlocked(state, attacker.Id) && AttackTargetOf(state, attacker) is { } headed
                && (headed.Player ?? (headed.Object is { } walkedTo ? state.Object(walkedTo)?.Controller : null)) is { } defends
                && state.Battlefield.Where(x => x.Controller == defends && Characteristics.Of(state, x).IsCreature).Select(x => TargetRef.Of(x.Id)).ToImmutableList() is { Count: > 0 } theirs
                && Decide(new YesNo(attacker.Controller, $"Have {attacker.Card.Name} assign its combat damage to a creature defending player controls?")).Yes)
            {
                var struck = Decide(new ChooseTargets(attacker.Controller, $"Choose the creature {attacker.Card.Name} assigns its combat damage to", theirs, 1, 1)).FirstOffered(theirs, theirs[0]);
                assignments.Add((attacker.Id, struck, power));
                continue;
            }

            if (blockers.Count == 0)
            {
                // A blocked creature stays blocked when its blockers are gone; only trample gets its damage through.
                if (!History.WasBlocked(state, attacker.Id) || tramples)
                    ToWhatItAttacks(attacker, traits, power);
                continue;
            }

            // "Rather than the attacking player, you assign the combat damage of each creature attacking you. You can divide that
            // creature's combat damage as you choose among any of the creatures blocking it": the defending player divides it, each
            // blocker but the last given what they choose (with trample, at least lethal to each, the rest to what it attacks).
            if (AttackTargetOf(state, attacker) is { IsPlayer: true } defending && DefenderAssigns(state, defending.Player.Value))
            {
                var left = power;
                for (var i = 0; i < blockers.Count && left > 0; i++)
                {
                    var blocker = blockers[i];
                    var lethalTo = Math.Max(0, LethalThreshold(Characteristics.Of(state, blocker)) - blocker.Damage);
                    if (traits.HasKeyword("Deathtouch"))
                        lethalTo = Math.Min(lethalTo, 1);
                    var least = tramples ? Math.Min(left, Math.Max(lethalTo, 1)) : 0;
                    var given = i == blockers.Count - 1 && !tramples ? left
                        : Math.Clamp(Decide(new ChooseNumber(defending.Player.Value, $"Assign how much of {attacker.Card.Name}'s {left} damage to {blocker.Card.Name}", least, left)).Number, least, left);
                    if (given > 0)
                        assignments.Add((attacker.Id, TargetRef.Of(blocker.Id), given));
                    left -= given;
                }
                if (left > 0 && tramples)
                    ToWhatItAttacks(attacker, traits, left);
                continue;
            }

            var remaining = Divided(attacker, traits, blockers, power, keepsRest: !tramples);
            if (remaining > 0 && tramples)
                ToWhatItAttacks(attacker, traits, remaining);
        }

        foreach (var blocker in state.Battlefield.Where(x => x.Blocking is not null).ToList())
        {
            if (!Deals(blocker))
                continue;
            var traits = Characteristics.Of(state, blocker);
            var attacked = blocker.BlockingAll.Select(state.Object).Where(x => x is { Attacking: true }).ToList();
            if (CombatDamageOf(traits) <= 0 || attacked.Count == 0)
                continue;
            // Banding: the attacking player assigns a blocker's damage among the band it blocks; here all of it to the member they choose.
            if (attacked.Count > 1 && state.BandList.FirstOrDefault(b => attacked.Any(a => b.Contains(a.Id))) is { } band)
            {
                var members = attacked.Where(a => band.Contains(a.Id)).Select(a => TargetRef.Of(a.Id)).ToImmutableList();
                var picked = Decide(new ChooseTargets(attacked[0].Controller, $"Choose which of your band takes {blocker.Card.Name}'s combat damage", members, 1, 1)).Targets?.Where(members.Contains).Select(x => (TargetRef?)x).FirstOrDefault() ?? members[0];
                attacked = attacked.Where(a => a.Id == picked.Object.Value).ToList();
            }
            // A creature blocking several attackers divides its damage among them in the same way.
            Divided(blocker, traits, attacked, CombatDamageOf(traits), keepsRest: true);
        }

        // Combat damage is dealt all at once: one damage event.
        var before = State.ThisTurnEventList.Count;
        DealDamageAtOnce(assignments, combat: true);
        MonarchTaken(before);
        InitiativeTaken(before);
    }

    /// <summary>
    /// "Whenever one or more creatures a player controls deal combat damage to the player who has the initiative, that
    /// creature's controller takes the initiative" (725.2).
    /// </summary>
    void InitiativeTaken(int from)
    {
        if (State.Initiative is not { } holder)
            return;
        var taker = State.ThisTurnEventList.Skip(from).OfType<DamageDealt>()
            .Where(hit => hit is { Combat: true, Amount: > 0, Source: not null } && hit.Target.Player == holder)
            .Select(hit => State.Object(hit.Source.Value)?.Controller).FirstOrDefault(x => x is not null && x != holder);
        if (taker is { } took)
            TakeInitiative(took, null);
    }

    /// <summary>A creature that deals combat damage to the monarch makes its controller the monarch (724.2).</summary>
    void MonarchTaken(int from)
    {
        if (State.Monarch is null)
            return;
        foreach (var hit in State.ThisTurnEventList.Skip(from).OfType<DamageDealt>().ToList())
            if (hit is { Combat: true, Amount: > 0, Source: { } dealer } && hit.Target.Player is { } struck && struck == State.Monarch
                && State.Object(dealer) is { } creature && creature.Controller != struck)
                BecomeMonarch(creature.Controller);
    }

    /// <summary>"You become the monarch": <paramref name="player"/> takes the monarch from whoever has it.</summary>
    internal void BecomeMonarch(PlayerId player)
    {
        if (State.Monarch != player && !Barred(player, BecomingTheMonarch))
        {
            Emit(new BecameMonarch(player));
            // "Exile target creature until an opponent becomes the monarch."
            foreach (var link in State.LinkedExileList.Where(x => x.MonarchNot is { } not && not != player).ToList())
            {
                Emit(new LinkedExileEnded(link.Source, ByMonarch: true));
                ReturnLinked(link);
            }
        }
    }
}
