using Splendor.Protocol.Contracts;
using Splendor.Server.Network;

namespace Splendor.Server.Domain;

internal sealed record Player(int Id, string Nickname, string Email, ClientSession Session)
{
    public LobbyPlayerDto ToLobbyDto() => new(Id, Nickname, Email, Session.IsConnected);
}
