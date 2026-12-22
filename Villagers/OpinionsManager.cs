using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Eremite.Characters.Villagers;
using Eremite.Services;

namespace ATS.RenameVillager;

internal static class OpinionsManager
{
    private const string _happy = "[happy]";
    private const string _normal = "[normal]";
    private const string _sad = "[sad]";
    private static readonly Dictionary<string, List<string>> Opinions = new(StringComparer.Ordinal);
    private static readonly System.Random Generator = new();

    internal static void Clear() => Opinions.Clear();
    internal static bool HasAnyOpinions => Opinions.Count != 0;
    internal static int CountFor(string header) => Opinions.TryGetValue(header, out var lines) ? lines.Count : 0;

    public static void LoadOpinions(string path)
    {
        Clear();

        string[] lines;
        try
        {
            lines = File.ReadAllLines(path, new UTF8Encoding(false, true));
        }
        catch (FileNotFoundException) { return; }
        catch (DirectoryNotFoundException) { return; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or DecoderFallbackException)
        {
            Plugin.LogWarning($"opinions.ini: {error.GetType().Name} ({error.HResult}){Environment.NewLine}{error.StackTrace}");
            return;
        }

        string currentKey = null;
        int rejected = 0;
        foreach (var line in lines)
        {
            var trimmed = line.Trim();

            if (trimmed.Length == 0 || trimmed[0] is ';' or '#') continue;

            if (trimmed.StartsWith("[", StringComparison.Ordinal))
            {
                currentKey = trimmed is _happy or _normal or _sad ? trimmed : null;
                if (currentKey == null) rejected++;
            }
            else if (currentKey != null && trimmed.IndexOf((char)0) < 0)
            {
                if (!Opinions.TryGetValue(currentKey, out var entries))
                    Opinions[currentKey] = entries = new List<string>();
                entries.Add(trimmed);
            }
            else rejected++;
        }
        if (rejected > 0) Plugin.LogWarning($"opinions.ini: ignored {rejected} invalid lines");
    }

    internal static string Preview(string message, int nameLength)
    {
        const int limit = 55;
        if (message.Length <= limit) return message;

        // Keep some of the first word if only the name would fit.
        var end = limit - 1;
        while (end > nameLength && !char.IsWhiteSpace(message[end])) end--;
        if (end <= nameLength)
        {
            end = limit - 1;
            if (char.IsHighSurrogate(message[end - 1])) end--;
        }
        return message.Substring(0, end).TrimEnd() + "…";
    }

    public static string GetRandomOpinion(Villager villager)
    {
        if (!villager || !villager.raceModel || string.IsNullOrWhiteSpace(villager.externalName)
            || Serviceable.EffectsService == null) return null;

        if (Generator.Next(100) >= PluginConfig.OpinionThreshold) return null;

        int resolve = VillagerEntry.Resolve(villager);
        var threshold = Serviceable.EffectsService.GetReputationTreshold(villager.raceModel);

        var key = resolve >= threshold ? _happy : resolve <= 0 ? _sad : _normal;

        if (!Opinions.TryGetValue(key, out var list)) return null;

        var opinion = list[Generator.Next(list.Count)];

        return $"{villager.externalName} {opinion}";
    }
}
