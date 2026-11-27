using System.Windows.Input;
using Poss.Win.Automation.Common.Keys.Enums;
using Poss.Win.Automation.Common.Structs;
using Poss.Win.Automation.Input;

namespace PoE.Automation;

public static class KeyBinding
{
    public static bool TryResolveStored(string? raw, out string sendKey, out string displayKey)
    {
        sendKey = string.Empty;
        displayKey = string.Empty;
        if (string.IsNullOrWhiteSpace(raw))
            return false;

        if (!KeyStroke.TryParseKey(raw.Trim(), out VirtualKey vk))
            return false;

        return TryFinalize(vk, out sendKey, out displayKey);
    }

    public static bool TryFromWpf(Key key, out string sendKey, out string displayKey)
    {
        sendKey = string.Empty;
        displayKey = string.Empty;

        var code = KeyInterop.VirtualKeyFromKey(key);
        if (code <= 0 || code > ushort.MaxValue)
            return false;
        if (!Enum.IsDefined(typeof(VirtualKey), (ushort)code))
            return false;

        return TryFinalize((VirtualKey)(ushort)code, out sendKey, out displayKey);
    }

    private static bool TryFinalize(VirtualKey vk, out string sendKey, out string displayKey)
    {
        sendKey = ToSendKey(vk);
        displayKey = ToDisplayKey(vk);
        return InputSimulator.TryParse($"{sendKey} Down", out _);
    }

    private static string ToSendKey(VirtualKey vk)
    {
        if (vk >= VirtualKey.D0 && vk <= VirtualKey.D9)
            return ((char)(ushort)vk).ToString();
        if (vk >= VirtualKey.A && vk <= VirtualKey.Z)
            return ((char)(ushort)vk).ToString();
        return vk.ToString();
    }

    private static string ToDisplayKey(VirtualKey vk)
    {
        if (vk >= VirtualKey.D0 && vk <= VirtualKey.D9)
            return ((char)(ushort)vk).ToString();
        if (vk >= VirtualKey.A && vk <= VirtualKey.Z)
            return ((char)(ushort)vk).ToString();

        return vk switch
        {
            VirtualKey.Semicolon => ";",
            VirtualKey.Equal => "=",
            VirtualKey.Comma => ",",
            VirtualKey.Minus => "-",
            VirtualKey.Period => ".",
            VirtualKey.Slash => "/",
            VirtualKey.Backtick => "`",
            VirtualKey.OpenBracket => "[",
            VirtualKey.Backslash => "\\",
            VirtualKey.CloseBracket => "]",
            VirtualKey.Quote => "'",
            _ => vk.ToString(),
        };
    }
}
