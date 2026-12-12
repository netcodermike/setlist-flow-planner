using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

record Song(string Title, double Bpm, [property: JsonRequired] int Key);

class Program
{
    private const string Usage = "Usage: dotnet run -- songs.json [--closer \"Exact song title\"]";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    static double Cost(Song a, Song b)
    {
        int distance = Math.Abs(a.Key - b.Key);
        distance = Math.Min(distance, 12 - distance);
        return Math.Abs(a.Bpm - b.Bpm) / 5 + distance * 2;
    }

    static List<Song> Parse(string json)
    {
        var songs = JsonSerializer.Deserialize<List<Song?>>(json, JsonOptions)
            ?? throw new ArgumentException("Expected a JSON array of songs");
        return songs.Select(song => song ?? throw new ArgumentException("A song cannot be null")).ToList();
    }

    static List<Song> Plan(IReadOnlyList<Song> songs, string? closerTitle = null)
    {
        if (songs.Count == 0)
            throw new ArgumentException("At least one song required");
        if (songs.Any(song => song.Bpm <= 0 || !double.IsFinite(song.Bpm) || song.Key < 0 || song.Key > 11
                              || string.IsNullOrWhiteSpace(song.Title)))
            throw new ArgumentException("Valid title, positive BPM and circle-of-fifths key index 0–11 required");

        var remaining = songs.Skip(1).ToList();
        var result = new List<Song> { songs[0] };
        Song? closer = null;
        if (closerTitle is not null)
        {
            var matches = songs.Where(song => song.Title.Equals(closerTitle, StringComparison.Ordinal)).ToArray();
            if (matches.Length != 1)
                throw new ArgumentException("The closer title must identify exactly one song");
            closer = matches[0];
            if (ReferenceEquals(closer, songs[0]))
                throw new ArgumentException("The closer must be different from the opener");
            remaining.Remove(closer);
        }

        while (remaining.Count > 0)
        {
            var next = remaining.OrderBy(song => Cost(result[^1], song)).ThenBy(song => song.Title, StringComparer.Ordinal).First();
            result.Add(next);
            remaining.Remove(next);
        }
        if (closer is not null)
            result.Add(closer);
        return result;
    }

    static int SelfTest()
    {
        var opener = new Song("Opener", 100, 0);
        var far = new Song("Far", 160, 6);
        var near = new Song("Near", 102, 1);
        var caseTie = new List<Song> { opener, near with { Title = "a" }, near with { Title = "B" } };
        if (Plan(new[] { opener, far, near })[1] != near || Cost(opener, opener) != 0
            || Plan(new[] { opener, far, near }, "Near")[^1] != near || Plan(caseTie)[1].Title != "B")
            throw new InvalidOperationException("Planning invariant failed");
        try
        {
            Parse("[{\"title\":\"Missing key\",\"bpm\":100}]");
            throw new InvalidOperationException("A song without a key was accepted");
        }
        catch (JsonException) { }
        try
        {
            Plan(new[] { new Song("bad", 0, 0) });
            throw new InvalidOperationException("An invalid tempo was accepted");
        }
        catch (ArgumentException) { }
        Console.WriteLine("Opener, optional closer, deterministic ordering, and input validation checks passed");
        return 0;
    }

    static int Main(string[] args)
    {
        try
        {
            if (args is ["--self-test"]) return SelfTest();
            if (args is ["--help"])
            {
                Console.WriteLine(Usage);
                return 0;
            }
            if (args.Length != 1 && (args.Length != 3 || args[1] != "--closer"))
                throw new ArgumentException(Usage);

            string? closer = args.Length == 3 ? args[2] : null;
            var plan = Plan(Parse(File.ReadAllText(args[0])), closer);
            Console.WriteLine(closer is null ? "SETLIST FLOW · first entry fixed as opener"
                : "SETLIST FLOW · opener and closer fixed");
            for (int i = 0; i < plan.Count; i++)
                Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{i + 1,2}. {plan[i].Title,-24} {plan[i].Bpm,6:F1} BPM  key-index {plan[i].Key}  transition {(i == 0 ? 0 : Cost(plan[i - 1], plan[i])):F1}"));
            Console.WriteLine("Greedy heuristic; key index means circle-of-fifths position, not pitch class.");
            return 0;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException
                                      or ArgumentException or InvalidOperationException)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }
}
