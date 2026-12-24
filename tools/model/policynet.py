"""The learned player: who wins from a position, and what each of a decision's options is worth (MTGEngine.Agents PolicyModel carries out the same).
The position's cards, its stack and its numbers are read together by a few layers of attention; the options are then laid beside what came of it,
each built from its kind, its card, its targets, attackers and blockers, looking at the position but not at each other. Used by policy.py."""
import torch
import torch.nn.functional as F
from torch import nn

import decisions

THEIR_LANDS = 21  # the summary number LandsInHand.theirs
HEADS, SCALE = 4, (1, 1, 0.25, 0.25, 0.25, 0.25, 0.25, 1, 1, 0.5, 1)  # tapped … doors, attacking


class Data:
    """A folder of decisions.py, its arrays on the graphics card when they fit (a batch is then put together there, at no cost)."""

    def __init__(self, folder, dev, names=None, rows_on=None):
        arrays, self.names = decisions.load(folder)
        self.dev, on = dev, rows_on or dev
        self.head, self.won = torch.from_numpy(arrays["head"].copy()), torch.from_numpy(arrays["won"].copy())
        # (Cards the model has no vector of are the unknown one, 0; the names of another folder are found by what they're called.)
        look = torch.arange(len(self.names), dtype=torch.int16)
        if names is not None:
            at = {n: i for i, n in enumerate(names)}
            look = torch.tensor([at.get(n, 0) for n in self.names], dtype=torch.int16)
        self.rows = {}
        for k in list(decisions.WIDTHS) + ["feats", "value"]:
            if len(arrays[k]) == 0:
                self.rows[k] = torch.zeros(tuple(arrays[k].shape), dtype=torch.float32 if k == "value" else torch.int16, device=on)
                continue
            t = torch.from_numpy(arrays[k].copy() if on == "cpu" else arrays[k]).to(on)
            if k in ("cards", "stack", "options"):
                column = 1 if k == "options" else 0
                t[:, column] = look.to(on)[t[:, column].int()]
            self.rows[k] = t
        # (What the judges say right after an option is carried out: the player may ask them, so it is something to go by and no label.)
        if self.rows["value"].ndim == 2 and self.rows["value"].shape[1] == 8:
            self.rows["words"], self.rows["value"] = self.rows["value"][:, 6:], self.rows["value"][:, :6]
        # (The lands in the opponent's hand, which older files tell: a player doesn't know them, and today's recordings have 0.)
        self.rows["feats"][:, THEIR_LANDS] = 0
        self.at = {k: torch.from_numpy(arrays[k + "_at"].copy()).to(on) for k in decisions.WIDTHS}
        self.on = on

    def __len__(self):
        return len(self.head)

    def ragged(self, key, which):
        """The rows of the decisions chosen, and of each which decision (in the batch) and which place it has."""
        at = self.at[key][which]
        count = at[:, 1]
        owner = torch.repeat_interleave(torch.arange(len(which), device=self.on), count)
        first = torch.cumsum(count, 0) - count
        place = torch.arange(len(owner), device=self.on) - first[owner]
        flat = at[owner, 0] + place
        return self.rows[key][flat].to(self.dev, torch.long), owner.to(self.dev), place.to(self.dev), flat

    def batch(self, which):
        w = which.to(self.on)
        n = len(which)
        out = {"head": self.head[which].to(self.dev).long(), "won": self.won[which].to(self.dev), "feats": self.rows["feats"][w].to(self.dev).float()}
        rows, owner, place, _ = self.ragged("cards", w)
        cards = torch.zeros((n, int(place.max()) + 1 if len(place) else 1, 16), dtype=torch.long, device=self.dev)
        cards[owner, place] = rows
        rows, owner, place, _ = self.ragged("stack", w)
        stack = torch.zeros((n, int(place.max()) + 1 if len(place) else 0, 4), dtype=torch.long, device=self.dev)
        if len(rows):
            stack[owner, place, :3], stack[owner, place, 3] = rows, 1
        rows, owner, _, _ = self.ragged("stacklinks", w)
        out |= {"cards": cards, "stack": stack, "stacklinks": (owner, rows[:, 0], rows[:, 1])}
        rows, owner, place, flat = self.ragged("options", w)
        first = torch.zeros(n, dtype=torch.long, device=self.dev)
        counts = self.at["options"][w][:, 1].to(self.dev)
        first = torch.cumsum(counts, 0) - counts
        links, whose, _, _ = self.ragged("links", w)
        out |= {"options": rows, "owner": owner, "place": place, "value": self.rows["value"][flat].to(self.dev), "links": torch.cat([first[whose, None] + links[:, :1], links[:, 1:]], 1), "whose": whose}
        if "words" in self.rows:
            out["words"] = self.rows["words"][flat].to(self.dev)
        return out


class Attend(nn.Module):
    """Attention and a thought: `x` looks at `to` (itself when not given)."""

    def __init__(self, width, drop, across=False):
        super().__init__()
        self.before, self.between, self.across = nn.LayerNorm(width), nn.LayerNorm(width), across
        self.query, self.keyvalue, self.join = nn.Linear(width, width), nn.Linear(width, 2 * width), nn.Linear(width, width)
        self.up, self.down, self.drop = nn.Linear(width, 2 * width), nn.Linear(2 * width, width), drop

    def forward(self, x, there, to=None):
        """there: (batch, looked at), or for options (options, looked at) with `to` the keys and values of each option's own position."""
        normed = self.before(x)
        split = lambda t: t.unflatten(-1, (HEADS, -1)).transpose(-3, -2)
        q = split(self.query(normed))
        k, v = (split(t) for t in self.keyvalue(normed if to is None else to).chunk(2, -1))
        drop = self.drop if self.training else 0
        out = F.scaled_dot_product_attention(q, k, v, attn_mask=there[:, None, None], dropout_p=drop)
        x = x + F.dropout(self.join(out.transpose(-3, -2).flatten(-2)), drop, self.training)
        return x + F.dropout(self.down(F.dropout(F.gelu(self.up(self.between(x))), drop, self.training)), drop, self.training)


class PolicyNet(nn.Module):
    def __init__(self, names, mean, std, width=128, layers=3, across=1, drop=0.1, forget=0.03, joint=0, words=0, facts=0):
        super().__init__()
        self.names, self.width, self.forget = names, width, forget
        self.shape = {"width": width, "layers": layers, "across": across} | ({"joint": joint} if joint else {}) | ({"words": words} if words else {}) | ({"facts": facts} if facts else {})
        self.register_buffer("mean", mean), self.register_buffer("std", std), self.register_buffer("scale", torch.tensor(SCALE))
        self.card = nn.Embedding(len(names), width)  # 0: a card it doesn't know
        # facts: what a card is and does (facts.py), beside the vector of its own.
        self.fact = nn.Linear(facts, width, bias=False) if facts else None
        if facts:
            self.register_buffer("facts", torch.zeros(len(names), facts))
            nn.init.zeros_(self.fact.weight)
        self.zone = nn.Embedding(8, width)  # zone and whose
        self.state = nn.Sequential(nn.Linear(11, width), nn.GELU(), nn.Linear(width, width))
        self.host, self.blocked = nn.Linear(width, width, bias=False), nn.Linear(width, width, bias=False)
        self.board = nn.Linear(len(mean), width)
        self.step = nn.Embedding(13 * 3, width)  # step and whose turn
        self.stacked, self.aimed = nn.Embedding(4, width), nn.Linear(width, width, bias=False)
        self.places = nn.Embedding(3, width)  # what a target is that isn't a card: the player, the opponent, something else
        self.body = nn.ModuleList(Attend(width, drop) for _ in range(layers))
        self.after = nn.LayerNorm(width)
        self.wins = nn.Linear(width, 1)
        self.kind, self.ability, self.mode = nn.Embedding(6, width), nn.Embedding(8, width), nn.Embedding(8, width)
        self.says = nn.Embedding(4, width)  # whether it says how to attack, how to block
        self.source, self.target, self.attacker = (nn.Linear(width, width, bias=False) for _ in range(3))
        self.pair = nn.Linear(2 * width, width)
        self.across = nn.ModuleList(Attend(width, drop, True) for _ in range(across))
        # joint: the position is read again for each option, with what the option does marked on its cards, so that they are weighed against each other.
        self.joint = nn.ModuleList(Attend(width, drop) for _ in range(joint))
        if joint:
            self.marks, self.opposite = nn.Embedding(5, width), nn.Linear(width, width, bias=False)  # target, attacker, blocker, blocked, source
            nn.init.normal_(self.marks.weight, std=0.1)
        self.finish = nn.LayerNorm(width)
        # An option's worth: what the hand-made evaluation would make of it, as far as that can be trusted, and what is to be added to that.
        self.guess, self.worth, self.trust = nn.Linear(width, 1), nn.Linear(width, 1), 0.84
        # words: the judges' word on what each option leaves behind.
        # (Recorded from the same deal as the label they share its luck: blunt, noise added in learning (in chance), and deaf, the share of decisions
        # learned without them, keep the network from trusting them for that.)
        self.blunt, self.deaf = 0.0, 0.0
        self.heard, self.straight = (nn.Linear(3, width), nn.Linear(2, 1, bias=False)) if words else (None, None)
        for e in (self.card, self.zone, self.step, self.stacked, self.places, self.kind, self.ability, self.mode, self.says):
            nn.init.normal_(e.weight, std=0.1)
        for z in (self.host, self.blocked, self.aimed, self.worth):
            nn.init.zeros_(z.weight)
        nn.init.zeros_(self.worth.bias)
        if words:
            nn.init.zeros_(self.heard.weight), nn.init.zeros_(self.heard.bias), nn.init.zeros_(self.straight.weight)

    def named(self, card):
        if self.training and self.forget > 0:
            card = torch.where(torch.rand(card.shape, device=card.device) < self.forget, 0, card)
        if self.fact is None:
            return self.card(card)
        own = self.card(card)
        if self.training:  # (now and then a card is only what it is and does)
            own = own * (torch.rand(card.shape, device=card.device) > 0.1)[..., None]
        return own + self.fact(self.facts)[card]

    def position(self, b):
        """The position's tokens (its numbers, the stack, the cards), which of them are there, and the vectors links point at: cards, then player, opponent, other."""
        cards, stack = b["cards"], b["stack"]
        n, most = cards.shape[:2]
        there = (cards != 0).any(-1)
        x = self.named(cards[:, :, 0]) + self.zone(cards[:, :, 1] * 2 + cards[:, :, 2]) + self.state((torch.cat([cards[:, :, 3:13], cards[:, :, 14:15]], -1).float() * self.scale).clamp(-6, 6))
        plain = torch.cat([x, self.places.weight.expand(n, -1, -1).to(x.dtype)], 1)
        spots = lambda p: torch.where(p >= 0, torch.where(p < most, p, most + 2), most - 1 - p.clamp(min=-3))
        rows = torch.arange(n, device=x.device)[:, None]
        on, blocks = cards[:, :, 13], cards[:, :, 15]
        x = x + self.host(plain[rows, spots(on)]) * (there & (on >= 0) & (cards[:, :, 1] == 0))[..., None] + self.blocked(plain[rows, spots(blocks)]) * (there & (blocks >= 0))[..., None]
        head = b["head"]
        step, own = head[:, 4], head[:, 5]
        if self.training:  # some without the step, so that a position is judged as well where it isn't known
            hide = torch.rand(n, device=x.device) < 0.15
            step, own = torch.where(hide, 12, step), torch.where(hide, 2, own)
        top = self.board(((b["feats"] - self.mean) / self.std).clamp(-8, 8)) + self.step(step * 3 + own)
        s = self.named(stack[:, :, 0]) + self.stacked(stack[:, :, 1] * 2 + stack[:, :, 2])
        if stack.shape[1]:
            owner, which, target = b["stacklinks"]
            s = s.index_put((owner, which), self.aimed(plain[owner, spots(target)]).to(s.dtype), accumulate=True)
        x = torch.cat([top[:, None], s, x], 1)
        there = torch.cat([torch.ones_like(there[:, :1]), stack[:, :, 3] > 0, there], 1)
        for layer in self.body:
            x = layer(x, there)
        x = self.after(x)
        links = torch.cat([x[:, 1 + stack.shape[1]:], plain[:, most:]], 1)
        return x, there, links, spots

    def forward(self, b, options=True):
        """The log-odds that the player wins, each option's worth (log-odds too; only the differences within a decision say anything), and the guess in it."""
        x, there, links, spots = self.position(b)
        wins = self.wins(x[:, 0])[:, 0]
        if not options or not len(b["options"]):
            return wins, None, None
        o, owner = b["options"], b["owner"]
        y = self.kind(o[:, 0]) + self.named(o[:, 1]) + self.ability(o[:, 3]) + self.mode(o[:, 4]) + self.says(o[:, 5] * 2 + o[:, 6])
        y = y + self.source(links[owner, spots(o[:, 2])]) * (o[:, 2] >= 0)[:, None]
        which, role, a, c = b["links"].unbind(1)
        first, second = links[b["whose"], spots(a)], links[b["whose"], spots(c.clamp(min=-3))]
        what = self.target(first) * (role == 0)[:, None] + self.attacker(first) * (role == 1)[:, None] + F.gelu(self.pair(torch.cat([first, second], -1))) * (role == 2)[:, None]
        y = y.index_add(0, which, what.to(y.dtype))
        words = None
        if self.heard is not None:
            words, known = b["words"], ~b["words"].isnan().any(-1)
            if self.training and self.deaf > 0:
                known = known & (torch.rand(len(x), device=x.device) >= self.deaf)[owner]
            if self.training and self.blunt > 0:
                words = words + self.blunt * torch.randn_like(words)
            words = torch.stack([centered(w.nan_to_num(0.5), owner, len(x), known) for w in words.unbind(1)], 1) * known[:, None] * 10
            y = y + self.heard(torch.cat([words, known[:, None]], 1).clamp(-6, 6).to(y.dtype))
        for layer in self.across:
            y = layer(y[:, None], there[owner], x[owner])[:, 0]
        if len(self.joint):
            z, front = x[owner], x.shape[1] - b["cards"].shape[1]
            mark = lambda which, at, what: z.index_put((which, front + at), what.to(z.dtype), accumulate=True)
            for r, place in ((0, a), (1, a), (2, a), (3, c)):
                on = (role == min(r, 2)) & (place >= 0)
                z = mark(which[on], place[on], self.marks.weight[r].expand(int(on.sum()), -1))
            on = (role == 2) & (a >= 0) & (c >= 0)
            z = mark(which[on], a[on], self.opposite(second[on]))
            z = mark(which[on], c[on], self.opposite(first[on]))
            on = (o[:, 2] >= 0).nonzero()[:, 0]
            z = mark(on, o[on, 2], self.marks.weight[4].expand(len(on), -1))
            z, all_there = torch.cat([y[:, None].to(z.dtype), z], 1), torch.cat([torch.ones_like(there[owner][:, :1]), there[owner]], 1)
            for layer in self.joint:
                z = layer(z, all_there)
            y = z[:, 0]
        y = self.finish(y)
        guess = self.guess(y)[:, 0]
        if words is not None:
            guess = guess + self.straight(words.to(guess.dtype))[:, 0]
        return wins, self.trust * guess + self.worth(y)[:, 0], guess


def centered(v, owner, count, weight=None):
    """Less the (weighted) mean of its decision."""
    w = torch.ones_like(v) if weight is None else weight.to(v.dtype)
    total = torch.zeros(count, device=v.device, dtype=v.dtype).index_add(0, owner, w)
    mean = torch.zeros(count, device=v.device, dtype=v.dtype).index_add(0, owner, v * w) / total.clamp(min=1e-9)
    return v - mean[owner]
