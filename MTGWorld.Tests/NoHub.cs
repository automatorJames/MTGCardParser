using Microsoft.AspNetCore.SignalR;
using MTGDuel.Server.Hubs;

namespace MTGWorld.Tests;

/// <summary>A hub with nobody on it.</summary>
public sealed class NoHub : IHubContext<DuelHub>, IHubClients, IClientProxy
{
    public IHubClients Clients => this;
    public IGroupManager Groups => throw new NotSupportedException();
    public IClientProxy All => this;
    public IClientProxy AllExcept(IReadOnlyList<string> excluded) => this;
    public IClientProxy Client(string id) => this;
    IClientProxy IHubClients<IClientProxy>.Clients(IReadOnlyList<string> ids) => this;
    public IClientProxy Group(string name) => this;
    public IClientProxy GroupExcept(string name, IReadOnlyList<string> excluded) => this;
    IClientProxy IHubClients<IClientProxy>.Groups(IReadOnlyList<string> names) => this;
    public IClientProxy User(string id) => this;
    public IClientProxy Users(IReadOnlyList<string> ids) => this;
    public Task SendCoreAsync(string method, object[] args, CancellationToken cancel = default) => Task.CompletedTask;
}
