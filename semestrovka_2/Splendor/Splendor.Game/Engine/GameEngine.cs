using Splendor.Game.Results;
using Splendor.Game.State;
using static Splendor.Game.Results.GameActionResult;

namespace Splendor.Game.Engine;

public sealed class GameEngine
{
    public GameEngine(IReadOnlyList<int> playerIds, int targetPoints = GameCatalog.DefaultTargetPoints,
        int? seed = null)
    {
        State = new GameState(playerIds, targetPoints, seed.HasValue ? new Random(seed.Value) : Random.Shared);
    }

    public GameState State { get; }
    public IReadOnlyList<PlayerState>? Standings { get; private set; }
    public string? EndReason { get; private set; }
    private PlayerState Player => State.CurrentPlayer;
    private BoardState Board => State.Board;

    public GameActionResult TakeGems(int playerId, IReadOnlyList<GemColor> gems)
    {
        if (CheckTurn(playerId, TurnPhase.PlayerTurn) is { } error)
            return error;
        if (!GemSelection.CanTake(State.BankGems, gems))
            return Reject(
                "Возьмите три разных цвета (или все доступные) либо два одинаковых из стопки от четырёх. Золото брать нельзя.");

        foreach (var gem in gems)
            State.Transfer((int)gem, 1);

        return ResolveAction(new GemsChanged([.. gems], Discarded: false));
    }

    public GameActionResult DiscardGems(int playerId, IReadOnlyList<GemColor> gems)
    {
        if (CheckTurn(playerId, TurnPhase.DiscardGems) is { } error)
            return error;

        int excess = Player.TotalGems - GameCatalog.MaxGemsInHand;
        if (gems.Count != excess)
            return Reject($"Верните ровно {excess} жет. в банк.");

        var counts = new int[GameCatalog.AllGemColorCount];
        foreach (var color in gems)
        {
            if (!Enum.IsDefined(color) || ++counts[(int)color] > Player.GetGemCount(color))
                return Reject("Вы выбрали жетоны, которых у вас нет.");
        }

        foreach (var color in gems)
            State.Transfer((int)color, -1);

        return ResolveAction(new GemsChanged([.. gems], Discarded: true));
    }

    public GameActionResult ReserveCard(int playerId, int? cardId = null, int? deckTier = null)
    {
        if (CheckTurn(playerId, TurnPhase.PlayerTurn) is { } error)
            return error;
        if (Player.ReservedCards.Count >= GameCatalog.MaxReservedCards)
            return Reject("В резерве уже три карты.");
        if (cardId.HasValue == deckTier.HasValue)
            return Reject("Выберите либо открытую карту, либо колоду.");

        int id;
        int? slot = null;
        if (deckTier is int tier)
        {
            if (tier is < 1 or > 3 || Board.DeckCount(tier) == 0)
                return Reject("Эта колода недоступна.");
            id = Board.Draw(tier);
        }
        else
        {
            id = cardId!.Value;
            if (!GameCatalog.CardsById.TryGetValue(id, out var card))
                return Reject("Неизвестная карта.");
            slot = Board.FindSlot(card);
            if (slot < 0)
                return Reject("Этой карты нет на столе.");
            Board.Refill(card.Tier, slot.Value);
        }

        Player.Reserve(new ReservedCardState(id, deckTier.HasValue));
        bool gold = State.BankGems[(int)GemColor.Gold] > 0;
        if (gold)
            State.Transfer((int)GemColor.Gold, 1);

        return ResolveAction(new CardReserved(id, slot, gold));
    }

    public GameActionResult BuyCard(int playerId, int cardId, bool fromReserved, int[]? payment = null)
    {
        if (CheckTurn(playerId, TurnPhase.PlayerTurn) is { } error)
            return error;
        if (!GameCatalog.CardsById.TryGetValue(cardId, out var card))
            return Reject("Неизвестная карта.");

        int? slot = fromReserved ? null : Board.FindSlot(card);
        if (fromReserved ? !Player.ReservedCards.Any(c => c.CardId == cardId) : slot < 0)
            return Reject("Карта недоступна в выбранном месте.");

        int[] bonuses = Player.GetBonuses();
        payment ??= PaymentCalculator.Calculate(card, Player.Gems, bonuses);
        if (payment is null || !PaymentCalculator.IsValid(card, Player.Gems, bonuses, payment))
            return Reject("Недостаточно жетонов или неверно указана оплата.");

        for (int i = 0; i < payment.Length; i++)
            State.Transfer(i, -payment[i]);

        if (slot.HasValue)
            Board.Refill(card.Tier, slot.Value);
        Player.Purchase(cardId);
        return ResolveAction(new CardBought(cardId, slot, [.. payment]));
    }

    public GameActionResult ChooseNoble(int playerId, int nobleId)
    {
        if (CheckTurn(playerId, TurnPhase.ChooseNoble) is { } error)
            return error;
        if (!State.PendingNobleIds.Contains(nobleId))
            return Reject("Выберите одного из доступных вельмож.");

        var visit = AwardNoble(nobleId);
        EndTurn();
        return new GameActionResult(null, [visit]);
    }

    private GameActionResult? CheckTurn(int playerId, TurnPhase required)
    {
        if (State.Phase == TurnPhase.GameOver)
            return Reject("Партия уже завершена.");
        if (playerId != Player.PlayerId)
            return Reject("Сейчас ход другого игрока.");
        if (State.Phase != required)
            return Reject(State.Phase switch
            {
                TurnPhase.DiscardGems => "Сначала верните лишние жетоны в банк.",
                TurnPhase.ChooseNoble => "Сначала выберите вельможу.",
                _ => "Это действие сейчас недоступно."
            });
        return null;
    }

    private GameActionResult ResolveAction(GameEvent action)
    {
        if (Player.TotalGems > GameCatalog.MaxGemsInHand)
        {
            State.Phase = TurnPhase.DiscardGems;
            return new GameActionResult(null, [action]);
        }

        var bonuses = Player.GetBonuses();
        int[] candidates = Board.NobleIds.Where(id =>
            GameCatalog.GetNoble(id).RequiredBonuses.Zip(bonuses).All(pair => pair.Second >= pair.First)).ToArray();

        if (candidates.Length > 1)
        {
            State.PendingNobleIds = Array.AsReadOnly(candidates);
            State.Phase = TurnPhase.ChooseNoble;
            return new GameActionResult(null, [action]);
        }

        GameEvent[] events = candidates.Length == 1 ? [action, AwardNoble(candidates[0])] : [action];
        EndTurn();
        return new GameActionResult(null, events);
    }

    private NobleVisited AwardNoble(int nobleId)
    {
        Board.RemoveNoble(nobleId);
        Player.ReceiveNoble(nobleId);
        State.PendingNobleIds = [];
        return new NobleVisited(nobleId);
    }

    private void EndTurn()
    {
        if (Player.Points >= State.TargetPoints)
            State.IsFinalRound = true;

        State.Phase = TurnPhase.PlayerTurn;
        for (int i = 0; i < State.Players.Count; i++)
        {
            if (State.IsFinalRound && State.CurrentPlayerIndex == State.Players.Count - 1)
            {
                Finish($"Завершён последний раунд. Цель партии — {State.TargetPoints} очк.");
                return;
            }

            State.TurnNumber++;
            if (HasLegalMove())
                return;
        }

        Finish("У всех игроков закончились доступные действия.");
    }

    // В пустом банке нельзя взять жетоны. При заполненном резерве может не остаться ни одного хода.
    private bool HasLegalMove()
    {
        if (GemSelection.DistinctRequired(State.BankGems) > 0)
            return true;

        var bonuses = Player.GetBonuses();
        bool CanBuy(int id) => PaymentCalculator.Calculate(GameCatalog.GetCard(id), Player.Gems, bonuses) is not null;
        bool canReserve = Player.ReservedCards.Count < GameCatalog.MaxReservedCards;
        for (int tier = 1; tier <= 3; tier++)
        {
            if (canReserve && Board.DeckCount(tier) > 0)
                return true;
            if (Board.GetRow(tier).Any(id => id.HasValue && (canReserve || CanBuy(id.Value))))
                return true;
        }

        return Player.ReservedCards.Any(card => CanBuy(card.CardId));
    }

    private void Finish(string reason)
    {
        State.Phase = TurnPhase.GameOver;
        EndReason = reason;
        Standings = State.Players.OrderByDescending(p => p.Points)
            .ThenBy(p => p.PurchasedCardCount).ToArray();
    }
}