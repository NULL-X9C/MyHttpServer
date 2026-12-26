using System.Net.Mail;
using System.Text.Json;
using Splendor.Game;
using Splendor.Game.Engine;
using Splendor.Game.Results;
using Splendor.Protocol.Contracts;
using Splendor.Protocol.Transport;
using Splendor.Server.Configuration;
using Splendor.Server.Domain;
using Splendor.Server.Network;

namespace Splendor.Server.Room;

internal sealed class GameRoom(ServerOptions options)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<int, Player> _players = [];
    private GameEngine? _engine;

    public async Task<bool> JoinAsync(ClientSession session, AuthRequestDto request, CancellationToken ct)
    {
        string nickname = request.Nickname.Trim();
        string email = request.Email.Trim();
        await _gate.WaitAsync(ct);
        try
        {
            if (ValidateLogin(nickname, email) is { } error)
            {
                await session.SendAsync(new AuthResponseDto(false, 0, error));
                return false;
            }

            int id = Enumerable.Range(1, GameCatalog.PlayersCount).First(i => !_players.ContainsKey(i));
            if (!await session.SendAsync(new AuthResponseDto(true, id)))
                return false;

            _players.Add(id, new Player(id, nickname, email, session));
            Console.WriteLine($"Игрок {id} вошёл. В комнате {_players.Count}/{GameCatalog.PlayersCount}.");
            await SendLobbyAsync();

            if (_players.Count == GameCatalog.PlayersCount && _players.Values.All(p => p.Session.IsConnected))
            {
                _engine = new GameEngine(_players.Keys.Order().ToArray(), options.TargetPoints, options.RandomSeed);
                Console.WriteLine("Партия началась.");
                await SendBoardAsync(_engine);
            }
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

    private string? ValidateLogin(string nickname, string email)
    {
        if (_engine is not null || _players.Count >= GameCatalog.PlayersCount)
            return "Комната заполнена. Дождитесь следующей партии.";
        if (nickname.Length is < 1 or > 24 || nickname.Any(char.IsControl))
            return "Никнейм должен содержать от 1 до 24 символов без переносов строк.";
        if (email.Length > 254 || email.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
            || !MailAddress.TryCreate(email, out var address) || address.Address != email)
            return "Укажите корректную электронную почту.";
        if (_players.Values.Any(p => p.Nickname.Equals(nickname, StringComparison.OrdinalIgnoreCase)))
            return "Никнейм уже занят.";
        if (_players.Values.Any(p => p.Email.Equals(email, StringComparison.OrdinalIgnoreCase)))
            return "Эта почта уже используется в комнате.";
        return null;
    }

    public async Task HandleAsync(ClientSession session, ProtocolMessage request, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var player = FindPlayer(session);
            if (player is null)
                return;

            if (_engine is null)
            {
                await session.SendAsync(new ErrorDto("Подождите, пока соберутся четыре игрока."));
                return;
            }

            GameActionResult result;
            try
            {
                result = Execute(_engine, player.Id, request);
            }
            catch (Exception ex) when (ex is JsonException or InvalidDataException)
            {
                await session.SendAsync(new ErrorDto("Некорректное тело команды."));
                return;
            }

            if (result.Error is { } error)
            {
                await session.SendAsync(new ErrorDto(error));
                return;
            }

            await SendBoardAsync(_engine, new TurnResult(player.Id, result.Events));
            if (_engine.State.Phase == TurnPhase.GameOver)
            {
                Console.WriteLine($"Партия завершена за {_engine.State.TurnNumber} ходов.");
                foreach (var member in _players.Values)
                    member.Session.Close();
                _players.Clear();
                _engine = null;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private static GameActionResult Execute(GameEngine engine, int id, ProtocolMessage request)
    {
        switch (request.Type)
        {
            case PacketType.TakeGems:
                return engine.TakeGems(id, request.Deserialize<TakeGemsDto>().Gems);
            case PacketType.DiscardGems:
                return engine.DiscardGems(id, request.Deserialize<DiscardGemsDto>().Gems);
            case PacketType.ReserveCard:
                var reserve = request.Deserialize<ReserveCardDto>();
                return engine.ReserveCard(id, reserve.CardId, reserve.DeckTier);
            case PacketType.BuyCard:
                var buy = request.Deserialize<BuyCardDto>();
                return engine.BuyCard(id, buy.CardId, buy.FromReserved, buy.Payment);
            case PacketType.ChooseNoble:
                return engine.ChooseNoble(id, request.Deserialize<ChooseNobleDto>().NobleId);
            default:
                return new GameActionResult("Ожидалась игровая команда.", []);
        }
    }

    public async Task LeaveAsync(ClientSession session)
    {
        await _gate.WaitAsync();
        try
        {
            var player = FindPlayer(session);
            if (player is null)
                return;

            _players.Remove(player.Id);
            Console.WriteLine($"Игрок {player.Id} вышел. В комнате {_players.Count}/{GameCatalog.PlayersCount}.");
            if (_engine is not null)
            {
                _engine = null;
                Console.WriteLine("Партия прервана. Оставшиеся игроки вернулись в лобби.");
            }
            await SendLobbyAsync();
        }
        finally
        {
            _gate.Release();
        }
    }

    private Player? FindPlayer(ClientSession session) => _players.Values.FirstOrDefault(p => p.Session == session);

    private Task SendLobbyAsync()
    {
        var update = new LobbyUpdateDto(_players.Values.OrderBy(p => p.Id).Select(p => p.ToLobbyDto()).ToArray(),
            GameCatalog.PlayersCount);
        return Task.WhenAll(_players.Values.Select(p => p.Session.SendAsync(update)));
    }

    private Task SendBoardAsync(GameEngine engine, TurnResult? turn = null)
    {
        var result = Snapshot.Results(engine, _players);
        return Task.WhenAll(_players.Values.Select(async player =>
        {
            if (turn is not null)
                foreach (var animation in turn.AnimationsFor(player.Id))
                    if (!await player.Session.SendAsync(animation))
                        return;

            bool sent = await player.Session.SendAsync(Snapshot.For(engine.State, _players, player.Id));
            if (sent && result is not null)
                await player.Session.SendAsync(result);
        }));
    }
}
