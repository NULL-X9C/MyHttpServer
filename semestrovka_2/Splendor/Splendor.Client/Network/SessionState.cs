using Splendor.Protocol.Contracts;
using Splendor.Protocol.Transport;

namespace Splendor.Client.Network;

public sealed class SessionState
{
    public int? PlayerId { get; private set; }
    public LobbyUpdateDto? Lobby { get; private set; }
    public GameStateSyncDto? Board { get; private set; }
    private readonly List<AnimationEventDto> _pendingEvents = [];
    public IReadOnlyList<AnimationEventDto> LastEvents { get; private set; } = [];
    public string? LobbyNotice { get; private set; }
    public GameOverDto? Result { get; private set; }
    public string? Error { get; private set; }

    public void Apply(ProtocolMessage message)
    {
        if (message.Type == PacketType.Error)
        {
            Error = message.Deserialize<ErrorDto>().Message;
            return;
        }

        if (PlayerId is null)
        {
            if (message.Type != PacketType.AuthResponse)
                throw new InvalidDataException("Ожидался ответ на вход.");

            var auth = message.Deserialize<AuthResponseDto>();
            if (auth.Success)
                PlayerId = auth.PlayerId;
            else
                Error = auth.ErrorMessage ?? "Сервер отклонил вход.";
            return;
        }

        switch (message.Type)
        {
            case PacketType.LobbyUpdate:
                Lobby = message.Deserialize<LobbyUpdateDto>();
                if (Board is not null)
                {
                    var left = Board.Players.FirstOrDefault(p => Lobby.Players.All(x => x.PlayerId != p.PlayerId));
                    LobbyNotice = $"{left?.Nickname ?? "Игрок"} покинул стол. Партия прервана. Когда соберутся четверо, начнётся новая.";
                }
                Board = null;
                LastEvents = [];
                _pendingEvents.Clear();
                Error = null;
                break;
            case PacketType.GameStateSync:
                Board = message.Deserialize<GameStateSyncDto>();
                Lobby = null;
                LobbyNotice = null;
                LastEvents = _pendingEvents.ToArray();
                _pendingEvents.Clear();
                Error = null;
                break;
            case PacketType.AnimationEvent:
                _pendingEvents.Add(message.Deserialize<AnimationEventDto>());
                break;
            case PacketType.GameOver:
                Result = message.Deserialize<GameOverDto>();
                Error = null;
                break;
            default:
                throw new InvalidDataException($"Неожиданный пакет от сервера {message.Type}.");
        }
    }
}
