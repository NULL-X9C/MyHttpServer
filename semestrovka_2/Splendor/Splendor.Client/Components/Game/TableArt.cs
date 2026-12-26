using Splendor.Game;

namespace Splendor.Client.Components.Game;

internal sealed class TableArt(IEnumerable<string> filenames)
{
    private readonly HashSet<string> _files = new(filenames, StringComparer.OrdinalIgnoreCase);
    public static TableArt Current { get; } = Load();

    private static TableArt Load()
    {
        var folder = new DirectoryInfo(Path.Combine(AppContext.BaseDirectory, "wwwroot", "cards"));
        return new TableArt(folder.Exists ? folder.EnumerateFiles("*.jpg").Select(f => f.Name) : []);
    }

    public (string Name, string? Image) Portrait(NobleDefinition noble)
    {
        var file = $"noble-{noble.Id}.jpg";
        if (!_files.Contains(file))
            return (noble.Name, null);

        var title = noble.Id switch
        {
            1 => "Король",
            2 => "Королева",
            3 => "Герцог",
            4 => "Герцогиня",
            5 => "Султан",
            6 => "Военачальник",
            7 => "Граф",
            8 => "Графиня",
            9 => "Покровитель искусств",
            10 => "Принцесса",
            _ => noble.Name
        };
        return (title, $"cards/{file}");
    }

    public string Illustration(CardDefinition card)
    {
        string stone = card.BonusColor switch
        {
            GemColor.White => "diamond",
            GemColor.Blue => "sapphire",
            GemColor.Green => "emerald",
            GemColor.Red => "ruby",
            GemColor.Black => "onyx",
            _ => throw new ArgumentOutOfRangeException(nameof(card))
        };
        var name = $"level-{card.Tier}-{stone}.jpg";
        return _files.Contains(name) ? $"cards/{name}" : $"cards/level-1-{stone}.jpg";
    }
}
