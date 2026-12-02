namespace PoE.dlls.GameData
{
    internal static class GameClientVersion
    {
        public static string? TryRead(string gameFolder)
        {
            string path = Path.Combine(gameFolder, "PathOfExile.exe");
            if (!File.Exists(path))
                return null;

            byte[] bytes = File.ReadAllBytes(path);
            ReadOnlySpan<byte> data = bytes;
            ReadOnlySpan<byte> needle = "tags/"u8;
            var found = new List<int[]>();
            int start = 0;
            while (start < data.Length)
            {
                int at = data[start..].IndexOf(needle);
                if (at < 0)
                    break;

                int cursor = start + at + needle.Length;
                if (!TryReadVersion(data, ref cursor, out int[] parts))
                {
                    start += at + needle.Length;
                    continue;
                }

                if (cursor < data.Length && IsTokenChar(data[cursor]))
                {
                    start = cursor;
                    continue;
                }

                found.Add(parts);
                start = cursor;
            }

            if (found.Count == 0)
                return null;

            int[] best = found
                .OrderByDescending(parts => parts.Length > 0 ? parts[0] : 0)
                .ThenByDescending(parts => parts.Length > 1 ? parts[1] : 0)
                .ThenByDescending(parts => parts.Length > 2 ? parts[2] : 0)
                .First();
            return string.Join('.', best);
        }

        private static bool TryReadVersion(ReadOnlySpan<byte> data, ref int cursor, out int[] parts)
        {
            parts = [];
            var numbers = new List<int>();
            while (cursor < data.Length && data[cursor] is >= (byte)'0' and <= (byte)'9')
            {
                int value = 0;
                int digits = 0;
                while (cursor < data.Length && data[cursor] is >= (byte)'0' and <= (byte)'9')
                {
                    value = value * 10 + (data[cursor] - '0');
                    cursor++;
                    digits++;
                    if (digits > 4)
                        return false;
                }

                numbers.Add(value);
                if (cursor >= data.Length || data[cursor] != (byte)'.')
                    break;

                cursor++;
            }

            if (numbers.Count < 2)
                return false;

            parts = numbers.ToArray();
            return true;
        }

        private static bool IsTokenChar(byte value) =>
            value is >= (byte)'0' and <= (byte)'9'
            or >= (byte)'A' and <= (byte)'Z'
            or >= (byte)'a' and <= (byte)'z';
    }
}
