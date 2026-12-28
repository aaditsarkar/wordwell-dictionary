using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WordwellDesktop;

internal sealed record Sense(
    [property: JsonPropertyName("p")] string Part,
    [property: JsonPropertyName("d")] string Definition,
    [property: JsonPropertyName("e")] string[] Examples,
    [property: JsonPropertyName("s")] string[] Synonyms);

internal sealed class DictionaryStore
{
    private readonly Assembly assembly = typeof(DictionaryStore).Assembly;
    private readonly string[] index;
    private readonly Dictionary<char, Dictionary<string, Sense[]>> shards = new();

    public DictionaryStore()
    {
        using var stream = Open("index");
        index = JsonSerializer.Deserialize<string[]>(stream) ?? [];
    }

    private Stream Open(string name) =>
        assembly.GetManifestResourceStream("Wordwell.Data." + name + ".json")
        ?? throw new InvalidOperationException("Dictionary data is missing.");

    public bool Contains(string word) =>
        Array.BinarySearch(index, word, StringComparer.Ordinal) >= 0;
    public IReadOnlyList<string> Words => index;

    public string[] Suggest(string prefix, int limit = 8)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return [];
        int start = Array.BinarySearch(index, prefix, StringComparer.Ordinal);
        if (start < 0) start = ~start;
        var result = new List<string>();
        for (int i = start; i < index.Length && result.Count < limit &&
             index[i].StartsWith(prefix, StringComparison.Ordinal); i++)
            result.Add(index[i]);
        return result.ToArray();
    }

    public Sense[] Lookup(string word)
    {
        if (word.Length == 0 || word[0] < 'a' || word[0] > 'z') return [];
        char letter = word[0];
        if (!shards.TryGetValue(letter, out var shard))
        {
            using var stream = Open(letter.ToString());
            shard = JsonSerializer.Deserialize<Dictionary<string, Sense[]>>(stream) ?? new();
            // Keep memory bounded while retaining the most recently used letters.
            if (shards.Count >= 3) shards.Remove(shards.Keys.First());
            shards[letter] = shard;
        }
        return shard.TryGetValue(word, out var senses) ? senses : [];
    }
}
