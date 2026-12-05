using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace PoE.dlls.GameData
{
    internal static class EldritchSheetDiff
    {
        public static string Build(string selected, string previous)
        {
            if (string.IsNullOrEmpty(selected) || string.IsNullOrEmpty(previous))
                return selected;

            var otherTables = Tables(previous);
            var html = new StringBuilder();
            int cursor = 0;
            foreach (Match sheet in Regex.Matches(selected, "<div class=\"sheet ([^\"]+)\">"))
            {
                int tableStart = selected.IndexOf("<table class=\"tiers\">", sheet.Index, StringComparison.Ordinal);
                int tableEnd = tableStart < 0 ? -1 : selected.IndexOf("</table>", tableStart, StringComparison.Ordinal);
                if (tableStart < 0 || tableEnd < 0)
                    continue;

                tableEnd += "</table>".Length;
                html.Append(selected, cursor, tableStart - cursor);
                otherTables.TryGetValue(sheet.Groups[1].Value, out string? otherTable);
                html.Append(Merge(selected[tableStart..tableEnd], otherTable));
                cursor = tableEnd;
            }

            html.Append(selected, cursor, selected.Length - cursor);
            string merged = html.ToString();
            const string extra = "tr.gone td{opacity:.55}tr.gone td.cat{text-decoration:line-through}tr.added td.cat{color:#8ec8ff}td.chg{background:#3a3420}";
            int style = merged.IndexOf("</style>", StringComparison.Ordinal);
            return style >= 0 ? merged.Insert(style, extra) : merged;
        }

        private static Dictionary<string, string> Tables(string html)
        {
            var tables = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match sheet in Regex.Matches(html, "<div class=\"sheet ([^\"]+)\">"))
            {
                int tableStart = html.IndexOf("<table class=\"tiers\">", sheet.Index, StringComparison.Ordinal);
                int tableEnd = tableStart < 0 ? -1 : html.IndexOf("</table>", tableStart, StringComparison.Ordinal);
                if (tableStart < 0 || tableEnd < 0)
                    continue;

                tables[sheet.Groups[1].Value] = html[tableStart..(tableEnd + "</table>".Length)];
            }

            return tables;
        }

        private static string Merge(string currentTable, string? otherTable)
        {
            List<ParsedRow> current = ParseRows(currentTable);
            List<ParsedRow> other = otherTable is null ? [] : ParseRows(otherTable);
            var otherByKey = new Dictionary<string, ParsedRow>(StringComparer.Ordinal);
            foreach (ParsedRow row in other)
                otherByKey[row.Key] = row;

            int firstData = currentTable.IndexOf("<td class=\"cat\">", StringComparison.Ordinal);
            int split = firstData < 0 ? currentTable.Length - "</table>".Length : currentTable.LastIndexOf("<tr", firstData, StringComparison.Ordinal);
            if (split < 0)
                split = currentTable.Length - "</table>".Length;

            var body = new StringBuilder();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (ParsedRow row in current)
            {
                seen.Add(row.Key);
                if (!otherByKey.TryGetValue(row.Key, out ParsedRow? before))
                    body.Append(Render(row, "added", null));
                else
                    body.Append(Render(row, "", before));
            }

            foreach (ParsedRow row in other)
            {
                if (seen.Contains(row.Key))
                    continue;
                body.Append(Render(row, "gone", null));
            }

            return currentTable[..split] + body + "</table>";
        }

        private static List<ParsedRow> ParseRows(string table)
        {
            var rows = new List<ParsedRow>();
            int search = 0;
            while (true)
            {
                int start = table.IndexOf("<tr", search, StringComparison.Ordinal);
                if (start < 0)
                    break;
                int end = table.IndexOf("</tr>", start, StringComparison.Ordinal);
                if (end < 0)
                    break;
                string row = table[start..(end + "</tr>".Length)];
                search = end + "</tr>".Length;
                if (!row.Contains("<td class=\"cat\">", StringComparison.Ordinal))
                    continue;

                var cells = Regex.Matches(row, "<td([^>]*)>(.*?)</td>", RegexOptions.Singleline);
                if (cells.Count < 4)
                    continue;

                var parsed = new ParsedRow
                {
                    Category = WebUtility.HtmlDecode(cells[0].Groups[2].Value),
                    Probability = WebUtility.HtmlDecode(cells[1].Groups[2].Value),
                    Weight = WebUtility.HtmlDecode(cells[2].Groups[2].Value),
                    Variant = WebUtility.HtmlDecode(cells[3].Groups[2].Value),
                };
                for (int i = 4; i < cells.Count; i++)
                {
                    string attrs = cells[i].Groups[1].Value;
                    Match color = Regex.Match(attrs, "class=\"([^\"]+)\"");
                    parsed.Values.Add((color.Success ? color.Groups[1].Value : "", WebUtility.HtmlDecode(cells[i].Groups[2].Value)));
                }

                Match key = Regex.Match(row, "data-row=\"([^\"]*)\"");
                parsed.Key = key.Success
                    ? WebUtility.HtmlDecode(key.Groups[1].Value)
                    : parsed.Category + "\u001f" + parsed.Variant;
                rows.Add(parsed);
            }

            return rows;
        }

        private static string Render(ParsedRow row, string rowClass, ParsedRow? other)
        {
            var html = new StringBuilder();
            html.Append("<tr");
            if (rowClass.Length > 0)
            {
                html.Append(" class=\"");
                html.Append(rowClass);
                html.Append('"');
            }

            html.Append(" data-row=\"");
            html.Append(WebUtility.HtmlEncode(row.Key));
            html.Append("\"><td class=\"cat\">");
            html.Append(WebUtility.HtmlEncode(row.Category));
            html.Append("</td><td");
            if (other != null && !string.Equals(row.Probability, other.Probability, StringComparison.Ordinal))
                html.Append(" class=\"chg\"");
            html.Append('>');
            html.Append(WebUtility.HtmlEncode(row.Probability));
            html.Append("</td><td");
            if (other != null && !string.Equals(row.Weight, other.Weight, StringComparison.Ordinal))
                html.Append(" class=\"chg\"");
            html.Append('>');
            html.Append(WebUtility.HtmlEncode(row.Weight));
            html.Append("</td><td class=\"var\">");
            html.Append(WebUtility.HtmlEncode(row.Variant));
            html.Append("</td>");
            for (int i = 0; i < row.Values.Count; i++)
            {
                (string css, string text) = row.Values[i];
                bool changed = other != null && (i >= other.Values.Count
                    || !string.Equals(text, other.Values[i].Text, StringComparison.Ordinal));
                html.Append("<td class=\"");
                html.Append(changed ? css + " chg" : css);
                html.Append("\">");
                html.Append(WebUtility.HtmlEncode(text));
                html.Append("</td>");
            }

            html.Append("</tr>");
            return html.ToString();
        }

        private sealed class ParsedRow
        {
            public string Key { get; set; } = "";
            public string Category { get; set; } = "";
            public string Probability { get; set; } = "";
            public string Weight { get; set; } = "";
            public string Variant { get; set; } = "";
            public List<(string Css, string Text)> Values { get; } = [];
        }
    }
}
