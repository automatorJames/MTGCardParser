using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;

namespace MTGWorld.Server;

/// <summary>Somebody who may sign in from elsewhere. <see cref="IsOwner"/> is this computer's owner, of whom there is one: they have the games here that are nobody's, and see to the accounts.</summary>
public sealed record WorldUser(int UserId, string Name, string Hash, bool IsOwner, bool IsEnabled, DateTime Created, DateTime? LastSignIn);

/// <summary>An account as the list of them has it, with how many games they have.</summary>
public sealed record UserView(int Id, string Name, bool Owner, bool Enabled, DateTime? LastSignIn, int Games);

/// <summary>A password that was just made: the only time it is to be seen.</summary>
public sealed record NewPassword(int Id, string Name, string Password);

/// <summary>
/// The accounts with which one signs in from elsewhere. This computer's owner makes them, on the menu; nobody signs themselves up. A password is
/// generated, shown once and kept only as a hash.
/// </summary>
public sealed class Accounts(WorldStore store)
{
    public const int Longest = 40;

    /// <summary>Nothing that looks like something else (0 and o, 1, l and i), as it is read off a message and typed.</summary>
    const string Letters = "abcdefghjkmnpqrstuvwxyz23456789";

    /// <summary>How long it is taken for granted that an account is as it was: another server on the same database may have changed it.</summary>
    static readonly TimeSpan Known = TimeSpan.FromSeconds(30);

    static readonly PasswordHasher<WorldUser> _hasher = new();
    /// <summary>Held against where there is no such account, so that a wrong name takes as long as a wrong password and doesn't say who has one.</summary>
    static readonly string _nobody = _hasher.HashPassword(null, Generate());

    readonly ConcurrentDictionary<int, (WorldUser User, DateTime At)> _known = new();

    const string Row = "select UserId, Name, Hash, IsOwner, IsEnabled, Created, LastSignIn from WorldUser";

    public IReadOnlyList<UserView> All() => store.Together(w => w.Query<UserView>("""
        select u.UserId Id, u.Name, u.IsOwner Owner, u.IsEnabled Enabled, u.LastSignIn, (select count(*) from WorldPlayer p where p.UserId = u.UserId or u.IsOwner = 1 and p.UserId is null) Games
        from WorldUser u order by u.IsOwner desc, u.Name
        """)).Select(x => x with { LastSignIn = x.LastSignIn is { } at ? DateTime.SpecifyKind(at, DateTimeKind.Utc) : null }).ToList();

    /// <summary>Makes an account. With <paramref name="owner"/> it is the one with which this computer's owner plays their own games from elsewhere.</summary>
    public NewPassword Create(string name, bool owner = false)
    {
        name = name?.Trim() ?? "";
        if (name.Length == 0 || name.Any(char.IsControl))
            throw new RefusedException("The account needs a name.");
        if (name.Length > Longest)
            throw new RefusedException($"That name is too long: {Longest} letters at most.");
        var password = Generate();
        return store.Together(w =>
        {
            if (w.Scalar<int>("select count(*) from WorldUser with (updlock, holdlock) where Name = @name", new { name }) > 0)
                throw new RefusedException($"There is an account called {name} already.");
            if (owner && w.Scalar<int>("select count(*) from WorldUser with (updlock, holdlock) where IsOwner = 1", null) > 0)
                throw new RefusedException("You have an account already.");
            var id = w.Scalar<int>("insert WorldUser (Name, Hash, IsOwner, IsEnabled, Created) output inserted.UserId values (@name, @hash, @owner, 1, sysutcdatetime())", new { name, hash = _hasher.HashPassword(null, password), owner });
            return new NewPassword(id, name, password);
        });
    }

    /// <summary>Another password for an account. Wherever they are signed in with the old one, they aren't any more.</summary>
    public NewPassword Reset(int id)
    {
        var (user, password) = (Need(id), Generate());
        store.Together(w => w.Execute("update WorldUser set Hash = @hash where UserId = @id", new { id, hash = _hasher.HashPassword(null, password) }));
        _known.TryRemove(id, out _);
        return new NewPassword(id, user.Name, password);
    }

    /// <summary>Whether they may sign in. One who may not is signed out too, and keeps their games.</summary>
    public void Enable(Visitor who, int id, bool on)
    {
        NotOneself(who, id);
        Need(id);
        store.Together(w => w.Execute("update WorldUser set IsEnabled = @on where UserId = @id", new { id, on }));
        _known.TryRemove(id, out _);
    }

    /// <summary>Takes an account away and all its games with it. The owner's games are this computer's, and stay.</summary>
    public void Delete(Visitor who, int id)
    {
        NotOneself(who, id);
        Need(id);
        // First of all nobody begins another game with it.
        Enable(who, id, false);
        foreach (var game in store.Together(w => w.Query<int>("select PlayerId from WorldPlayer where UserId = @id", new { id })))
            store.End(game);
        store.Together(w => w.Execute("delete WorldUser where UserId = @id", new { id }));
        _known.TryRemove(id, out _);
    }

    static void NotOneself(Visitor who, int id)
    {
        if (who.Account == id)
            throw new RefusedException("You are signed in with that account yourself. Do it at the computer the game runs on.");
    }

    /// <summary>Whoever that name and password belong to, or null; signed in as of now.</summary>
    public Visitor SignIn(string name, string password)
    {
        name = name?.Trim() ?? "";
        var user = name.Length is 0 or > Longest ? null : store.Together(w => w.Single<WorldUser>(Row + " where Name = @name", new { name }));
        var right = _hasher.VerifyHashedPassword(user, user?.Hash ?? _nobody, password ?? "") is not PasswordVerificationResult.Failed;
        if (user is not { IsEnabled: true } || !right)
            return null;
        store.Together(w => w.Execute("update WorldUser set LastSignIn = sysutcdatetime() where UserId = @UserId", new { user.UserId }));
        return Of(user);
    }

    /// <summary>Whoever signed in with an account when its stamp was that, if they still may; or null.</summary>
    public Visitor Still(int id, string stamp) => Get(id) is { IsEnabled: true } user && Of(user) is var who && who.Stamp == stamp ? who : null;

    /// <summary>Whether somebody who came in is still welcome.</summary>
    public bool Still(Visitor who) => who.Account is not { } id || Still(id, who.Stamp) is not null;

    static Visitor Of(WorldUser x) => new(x.UserId, x.Name, x.IsOwner, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(x.Hash)), 0, 8));

    WorldUser Get(int id)
    {
        if (_known.TryGetValue(id, out var there) && DateTime.UtcNow - there.At < Known)
            return there.User;
        var user = store.Together(w => w.Single<WorldUser>(Row + " where UserId = @id", new { id }));
        _known[id] = (user, DateTime.UtcNow);
        return user;
    }

    WorldUser Need(int id) => store.Together(w => w.Single<WorldUser>(Row + " where UserId = @id", new { id })) ?? throw new RefusedException("There is no such account any more.");

    /// <summary>Twelve letters in three groups.</summary>
    static string Generate() => string.Join('-', RandomNumberGenerator.GetItems<char>(Letters, 12).Chunk(4).Select(x => new string(x)));
}
