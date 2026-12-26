namespace Splendor.Game;

public static class GameCatalog
{
    public const int StandardColorCount = 5;
    public const int AllGemColorCount = 6;
    public const int PlayersCount = 4;
    public const int StandardBankGemCount = 7;
    public const int GoldBankGemCount = 5;
    public const int BoardNoblesCount = PlayersCount + 1;
    public const int BoardSlotsPerTier = 4;
    public const int MaxGemsInHand = 10;
    public const int MaxReservedCards = 3;
    public const int DefaultTargetPoints = 15;

    public static IReadOnlyList<CardDefinition> AllCards { get; }
    public static IReadOnlyDictionary<int, CardDefinition> CardsById { get; }

    public static IReadOnlyList<NobleDefinition> AllNobles { get; }
    public static IReadOnlyDictionary<int, NobleDefinition> NoblesById { get; }

    static GameCatalog()
    {
        var cards = BuildOfficialCards();
        AllCards = cards;
        CardsById = cards.ToDictionary(c => c.Id);

        var nobles = BuildOfficialNobles();
        AllNobles = nobles;
        NoblesById = nobles.ToDictionary(n => n.Id);
    }

    public static CardDefinition GetCard(int id) => CardsById[id];

    public static NobleDefinition GetNoble(int id) => NoblesById[id];

    private static List<CardDefinition> BuildOfficialCards()
    {
        var list = new List<CardDefinition>();
        int id = 1;

        // Уровень 1
        for (int c = 0; c < StandardColorCount; c++)
        {
            var bonus = (GemColor)c;
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (1, 3))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (4, 2), (2, 1))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (1, 2), (4, 2))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (1, 2), (2, 2), (4, 1))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (0, 1), (1, 3), (2, 1))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (1, 1), (2, 1), (3, 1), (4, 1))));
            list.Add(new CardDefinition(id++, 1, bonus, 0, ShiftCost(c, (1, 1), (2, 1), (3, 2), (4, 1))));
            list.Add(new CardDefinition(id++, 1, bonus, 1, ShiftCost(c, (2, 4))));
        }

        // Уровень 2
        for (int c = 0; c < StandardColorCount; c++)
        {
            var bonus = (GemColor)c;
            list.Add(new CardDefinition(id++, 2, bonus, 1, ShiftCost(c, (2, 3), (3, 2), (4, 2))));
            list.Add(new CardDefinition(id++, 2, bonus, 1, ShiftCost(c, (0, 2), (1, 3), (3, 3))));
            list.Add(new CardDefinition(id++, 2, bonus, 2, ShiftCost(c, (3, 5))));
            list.Add(new CardDefinition(id++, 2, bonus, 2, ShiftCost(c, (3, 5), (4, 3))));
            list.Add(new CardDefinition(id++, 2, bonus, 2, ShiftCost(c, (2, 1), (3, 4), (4, 2))));
            list.Add(new CardDefinition(id++, 2, bonus, 3, ShiftCost(c, (0, 6))));
        }

        // Уровень 3
        for (int c = 0; c < StandardColorCount; c++)
        {
            var bonus = (GemColor)c;
            list.Add(new CardDefinition(id++, 3, bonus, 3, ShiftCost(c, (1, 3), (2, 3), (3, 5), (4, 3))));
            list.Add(new CardDefinition(id++, 3, bonus, 4, ShiftCost(c, (4, 7))));
            list.Add(new CardDefinition(id++, 3, bonus, 4, ShiftCost(c, (0, 3), (3, 3), (4, 6))));
            list.Add(new CardDefinition(id++, 3, bonus, 5, ShiftCost(c, (0, 3), (4, 7))));
        }

        return list;
    }

    private static List<NobleDefinition> BuildOfficialNobles()
    {
        return
        [
            new NobleDefinition(1, "Екатерина Медичи", 3, MakeCost(white: 4, blue: 4)),
            new NobleDefinition(2, "Елизавета Австрийская", 3, MakeCost(blue: 4, green: 4)),
            new NobleDefinition(3, "Изабелла Кастильская", 3, MakeCost(green: 4, red: 4)),
            new NobleDefinition(4, "Карл V Габсбург", 3, MakeCost(red: 4, black: 4)),
            new NobleDefinition(5, "Мария Стюарт", 3, MakeCost(black: 4, white: 4)),

            new NobleDefinition(6, "Франциск I", 3, MakeCost(white: 3, blue: 3, green: 3)),
            new NobleDefinition(7, "Генрих VIII", 3, MakeCost(blue: 3, green: 3, red: 3)),
            new NobleDefinition(8, "Анна Бретонская", 3, MakeCost(green: 3, red: 3, black: 3)),
            new NobleDefinition(9, "Сулейман Великолепный", 3, MakeCost(red: 3, black: 3, white: 3)),
            new NobleDefinition(10, "Никколо Макиавелли", 3, MakeCost(black: 3, white: 3, blue: 3))
        ];
    }

    private static int[] ShiftCost(int baseColor, params (int Offset, int Amount)[] entries)
    {
        int[] cost = new int[StandardColorCount];
        foreach ((int offset, int amount) in entries)
        {
            cost[(baseColor + offset) % StandardColorCount] = amount;
        }

        return cost;
    }

    private static int[] MakeCost(int white = 0, int blue = 0, int green = 0, int red = 0, int black = 0)
    {
        return [white, blue, green, red, black];
    }
}
