using System.Text.RegularExpressions;

namespace NexaPlay.Infrastructure.Platform;

internal static class SteamLaunchConfiguration
{
    internal static bool UpsertLaunchOptions(List<string> lines, string appId, string launchOptions)
    {
        var root = FindBlock(lines, 0, lines.Count - 1, "UserLocalConfigStore");
        if (!root.found) return false;
        var software = FindBlock(lines, root.open + 1, root.close - 1, "Software");
        if (!software.found) return false;
        var valve = FindBlock(lines, software.open + 1, software.close - 1, "Valve");
        if (!valve.found) return false;
        var steam = FindBlock(lines, valve.open + 1, valve.close - 1, "Steam");
        if (!steam.found) return false;
        var apps = FindBlock(lines, steam.open + 1, steam.close - 1, "apps");
        if (!apps.found)
        {
            var indent = GetIndent(lines[steam.keyLine]) + "\t";
            lines.InsertRange(steam.close, new[] { $"{indent}\"apps\"", indent + "{", indent + "}" });
            return UpsertLaunchOptions(lines, appId, launchOptions);
        }

        var appBlock = FindBlock(lines, apps.open + 1, apps.close - 1, appId);
        if (!appBlock.found)
        {
            var indent = GetIndent(lines[apps.keyLine]) + "\t";
            var escapedValue = EscapeVdfValue(launchOptions);
            var insertAt = apps.close;
            lines.Insert(insertAt++, $"{indent}\"{appId}\"");
            lines.Insert(insertAt++, $"{indent}{{");
            lines.Insert(insertAt++, $"{indent}\t\"LaunchOptions\"\t\t\"{escapedValue}\"");
            lines.Insert(insertAt, $"{indent}}}");
            return true;
        }

        var launchLineIdx = FindKeyLine(lines, appBlock.open + 1, appBlock.close - 1, "LaunchOptions");
        var appIndent = GetIndent(lines[appBlock.keyLine]) + "\t";
        var escaped = EscapeVdfValue(launchOptions);
        var newLine = $"{appIndent}\"LaunchOptions\"\t\t\"{escaped}\"";
        if (launchLineIdx >= 0)
            lines[launchLineIdx] = newLine;
        else
            lines.Insert(appBlock.close, newLine);

        return true;
    }

    private static (bool found, int keyLine, int open, int close) FindBlock(List<string> lines, int start, int end, string key)
    {
        var depth = 0;
        for (var i = start; i <= end; i++)
        {
            var token = lines[i].Trim();
            if (token == "{") { depth++; continue; }
            if (token == "}") { depth--; continue; }
            if (depth != 0) continue;
            if (!TryExtractQuotedKey(lines[i], out var lineKey) ||
                !string.Equals(lineKey, key, StringComparison.OrdinalIgnoreCase))
                continue;

            var open = -1;
            for (var j = i + 1; j <= end; j++)
            {
                var t = lines[j].Trim();
                if (string.IsNullOrWhiteSpace(t)) continue;
                if (t == "{")
                {
                    open = j;
                    break;
                }
                break;
            }
            if (open < 0) continue;
            var close = FindMatchingBrace(lines, open, end);
            if (close > open)
                return (true, i, open, close);
        }
        return (false, -1, -1, -1);
    }

    private static int FindMatchingBrace(List<string> lines, int openIndex, int end)
    {
        var depth = 0;
        for (var i = openIndex; i <= end; i++)
        {
            var t = lines[i].Trim();
            if (t == "{") depth++;
            else if (t == "}")
            {
                depth--;
                if (depth == 0) return i;
            }
        }
        return -1;
    }

    private static int FindKeyLine(List<string> lines, int start, int end, string key)
    {
        var depth = 0;
        for (var i = start; i <= end; i++)
        {
            var token = lines[i].Trim();
            if (token == "{") { depth++; continue; }
            if (token == "}") { depth--; continue; }
            if (depth != 0) continue;
            if (TryExtractQuotedKey(lines[i], out var lineKey) &&
                string.Equals(lineKey, key, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static bool TryExtractQuotedKey(string line, out string key)
    {
        key = string.Empty;
        var m = Regex.Match(line, "^\\s*\"([^\"]+)\"");
        if (!m.Success) return false;
        key = m.Groups[1].Value;
        return true;
    }

    private static string GetIndent(string line)
    {
        var i = 0;
        while (i < line.Length && char.IsWhiteSpace(line[i])) i++;
        return line[..i];
    }

    private static string EscapeVdfValue(string value)
    {
        return value
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"");
    }
}
