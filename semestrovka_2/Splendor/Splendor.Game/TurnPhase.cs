namespace Splendor.Game;

public enum TurnPhase : byte
{
    Lobby = 0,
    PlayerTurn = 1,
    DiscardGems = 2,
    ChooseNoble = 3,
    GameOver = 5
}
