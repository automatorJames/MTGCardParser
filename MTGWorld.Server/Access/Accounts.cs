using System.Collections.Concurrent;

namespace MTGWorld.Server;

/// <summary>Somebody who may play from elsewhere, known by the address they show Cloudflare. <see cref="IsOwner"/> is this computer's owner, of whom there is one: they have the games here that are nobody's, and see to the accounts.</summary>
public sealed record WorldUser(int UserId, string Name, string Email, bool IsOwner, bool IsEnabled, DateTime? LastSignIn);

/// <summary>An account as the list of them has it, with how many games they have.</summary>
public sealed record UserView(int Id, string Name, string Email, bool Owner, bool Enabled, DateTime? LastHere, int Games);

/// <summary>What there is to say of an account. With <see cref="Own"/> it is this computer's owner's.</summary>
public sealed record UserInput(string Email, string Name = null, bool Own = false);

/// <summary>
/// Who plays from elsewhere: everyone Cloudflare Access lets by, as it lets nobody by who hasn't shown that an address is theirs, and says which it was.
/// An account begins with somebody's first visit, and keeps their games apart. This computer's owner can keep somebody out, on the menu.
/// </summary>
public sealed class Accounts(WorldStore store)
{
    public const int Longest = 40;

    /// <summary>How long it is taken for granted that an account is as it was: another server on the same database may have changed it.</summary>
    static readonly TimeSpan Known = TimeSpan.FromSeconds(30);

    readonly ConcurrentDictionary<string, (WorldUser User, DateTime At)> _known = new();
    readonly Lock _entering = new();

    const string Row = "select UserId, Name, Email, IsOwner, IsEnabled, LastSignIn from WorldUser";

    public IReadOnlyList<UserView> All() => store.Together(w => w.Query<UserView>("""
        select u.UserId Id, u.Name, u.Email, u.IsOwner Owner, u.IsEnabled Enabled, u.LastSignIn LastHere, (select count(*) from WorldPlayer p where p.Practice = 0 and (p.UserId = u.UserId or u.IsOwner = 1 and p.UserId is null)) Games
        from WorldUser u order by u.IsOwner desc, u.Name
        """)).Select(x => x with { LastHere = x.LastHere is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null }).ToList();

    public int Create(UserInput input)
    {
        var id = store.Together(w =>
        {
            var x = Checked(w, input, 0);
            return w.Scalar<int>("insert WorldUser (Name, Email, IsOwner, IsEnabled, Created) output inserted.UserId values (@Name, @Email, @Own, 1, sysutcdatetime())", x);
        });
        _known.Clear();
        return id;
    }

    /// <summary>Another name or address for an account. One that turns out to be this computer's owner's stays that, and its games become this computer's.</summary>
    public void Change(Visitor who, int id, UserInput input)
    {
        var user = Need(id);
        if (Address(input.Email) != user.Email)
            NotOneself(who, id);
        store.Together(w =>
        {
            var x = Checked(w, input with { Own = input.Own && !user.IsOwner }, id);
            w.Execute("update WorldUser set Name = @Name, Email = @Email, IsOwner = @owner where UserId = @id", new { x.Name, x.Email, owner = x.Own || user.IsOwner, id });
            if (x.Own)
                w.Execute("update WorldPlayer set UserId = null where UserId = @id", new { id });
            return 0;
        });
        _known.Clear();
    }

    /// <summary>Whether they may play. One who may not keeps their games.</summary>
    public void Enable(Visitor who, int id, bool on)
    {
        NotOneself(who, id);
        Need(id);
        store.Together(w => w.Execute("update WorldUser set IsEnabled = @on where UserId = @id", new { id, on }));
        _known.Clear();
    }

    /// <summary>Takes an account away and all its games with it. The owner's games are this computer's, and stay.</summary>
    public void Delete(Visitor who, int id)
    {
        // First of all nobody begins another game with it.
        Enable(who, id, false);
        foreach (var game in store.Together(w => w.Query<int>("select PlayerId from WorldPlayer where UserId = @id", new { id })))
            store.End(game);
        store.Together(w => w.Execute("delete WorldUser where UserId = @id", new { id }));
        _known.Clear();
    }

    static void NotOneself(Visitor who, int id)
    {
        if (who.Account == id)
            throw new RefusedException("That is the account you are here with. Do it at the computer the game runs on.");
    }

    static string Address(string email) => email?.Trim().ToLowerInvariant() ?? "";

    static bool Sound(string email) =>
        email.Length is >= 3 and <= 254 && !email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) && email.Split('@') is [{ Length: > 0 }, { Length: > 0 }];

    static string Front(string email, int most) => email.Split('@')[0] is var front && front.Length > most ? front[..most] : front;

    static UserInput Checked(Work w, UserInput x, int id)
    {
        var email = Address(x.Email);
        if (!Sound(email))
            throw new RefusedException("The account needs an email address: the one they show Cloudflare.");
        var name = x.Name?.Trim() is { Length: > 0 } said ? said : Front(email, Longest);
        if (name.Length > Longest || name.Any(char.IsControl))
            throw new RefusedException($"That name won\u2019t do: {Longest} letters at most, on one line.");
        if (w.Scalar<int>("select count(*) from WorldUser with (updlock, holdlock) where Email = @email and UserId <> @id", new { email, id }) > 0)
            throw new RefusedException($"There is an account for {email} already.");
        if (w.Scalar<int>("select count(*) from WorldUser with (updlock, holdlock) where Name = @name and UserId <> @id", new { name, id }) > 0)
            throw new RefusedException($"There is an account called {name} already.");
        if (x.Own && w.Scalar<int>("select count(*) from WorldUser with (updlock, holdlock) where IsOwner = 1", null) > 0)
            throw new RefusedException("You have an account already.");
        return new UserInput(email, name, x.Own);
    }

    /// <summary>Whoever comes with that address: somebody new gets an account, called by the front of it. Null if it is no address, or the owner keeps them out.</summary>
    public Visitor Enter(string email)
    {
        if (By(email) is { } known)
            return known;
        email = Address(email);
        if (!Sound(email))
            return null;
        // A page asks for many things at once as it is first opened.
        lock (_entering)
        {
            if (store.Together(w => w.Scalar<int>("select count(*) from WorldUser where Email = @email", new { email })) == 0)
            {
                var names = All().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var front = Front(email, Longest - 5);
                Create(new(email, Enumerable.Range(1, 9999).Select(n => n == 1 ? front : $"{front} {n}").First(x => !names.Contains(x))));
            }
        }
        return By(email);
    }

    /// <summary>Whoever has that address, if they may play; or null.</summary>
    public Visitor By(string email)
    {
        email = Address(email);
        if (email.Length is 0 or > 254)
            return null;
        if (!_known.TryGetValue(email, out var there) || DateTime.UtcNow - there.At >= Known)
        {
            var user = store.Together(w =>
            {
                var x = w.Single<WorldUser>(Row + " where Email = @email", new { email });
                if (x is { IsEnabled: true })
                    w.Execute("update WorldUser set LastSignIn = sysutcdatetime() where UserId = @UserId and (LastSignIn is null or LastSignIn < dateadd(minute, -10, sysutcdatetime()))", new { x.UserId });
                return x;
            });
            if (_known.Count > 1000)
                _known.Clear();
            _known[email] = there = (user, DateTime.UtcNow);
        }
        return there.User is { IsEnabled: true } found ? new(found.UserId, found.Name, found.IsOwner, found.Email) : null;
    }

    /// <summary>Whether somebody who came in is still welcome.</summary>
    public bool Still(Visitor who) => who.Account is null || By(who.Email)?.Account == who.Account;

    WorldUser Need(int id) => store.Together(w => w.Single<WorldUser>(Row + " where UserId = @id", new { id })) ?? throw new RefusedException("There is no such account any more.");
}
