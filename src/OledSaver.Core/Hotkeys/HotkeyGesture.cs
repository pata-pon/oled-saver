using System;
using System.Collections.Generic;
using System.Linq;
using OledSaver.Core.Models;

namespace OledSaver.Core.Hotkeys;

public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, uint VirtualKey)
{
	public bool IsValid
	{
		get
		{
			if (VirtualKey != 0)
			{
				return Modifiers != HotkeyModifiers.None;
			}
			return false;
		}
	}

	private static readonly Dictionary<string, uint> KeyNames;

	private static readonly Dictionary<uint, string> KeyNameLookup;

	static HotkeyGesture()
	{
		KeyNames = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
		{
			["Backspace"] = 8u,
			["Tab"] = 9u,
			["Enter"] = 13u,
			["Return"] = 13u,
			["Pause"] = 19u,
			["CapsLock"] = 20u,
			["Esc"] = 27u,
			["Escape"] = 27u,
			["Space"] = 32u,
			["PageUp"] = 33u,
			["PageDown"] = 34u,
			["End"] = 35u,
			["Home"] = 36u,
			["Left"] = 37u,
			["Up"] = 38u,
			["Right"] = 39u,
			["Down"] = 40u,
			["Insert"] = 45u,
			["Delete"] = 46u,
			["Num0"] = 96u,
			["Num1"] = 97u,
			["Num2"] = 98u,
			["Num3"] = 99u,
			["Num4"] = 100u,
			["Num5"] = 101u,
			["Num6"] = 102u,
			["Num7"] = 103u,
			["Num8"] = 104u,
			["Num9"] = 105u,
			["Multiply"] = 106u,
			["Add"] = 107u,
			["Subtract"] = 109u,
			["Decimal"] = 110u,
			["Divide"] = 111u
		};
		KeyNameLookup = (from pair in KeyNames
			group pair by pair.Value).ToDictionary((IGrouping<uint, KeyValuePair<string, uint>> group) => group.Key, (IGrouping<uint, KeyValuePair<string, uint>> group) => group.First().Key);
		for (char c = 'A'; c <= 'Z'; c = (char)(c + 1))
		{
			KeyNames[c.ToString()] = c;
			KeyNameLookup[c] = c.ToString();
		}
		for (char c2 = '0'; c2 <= '9'; c2 = (char)(c2 + 1))
		{
			KeyNames[c2.ToString()] = c2;
			KeyNameLookup[c2] = c2.ToString();
		}
		for (int num = 1; num <= 24; num++)
		{
			uint num2 = (uint)(112 + num - 1);
			string text = $"F{num}";
			KeyNames[text] = num2;
			KeyNameLookup[num2] = text;
		}
	}

	public static bool TryParse(string? text, out HotkeyGesture gesture)
	{
		gesture = default;
		if (string.IsNullOrWhiteSpace(text))
		{
			return false;
		}
		HotkeyModifiers hotkeyModifiers = HotkeyModifiers.None;
		uint num = 0u;
		string[] array = text.Split('+', StringSplitOptions.RemoveEmptyEntries);
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i].Trim();
			if (text2.Length == 0)
			{
				return false;
			}
			switch (text2.ToLowerInvariant())
			{
			case "ctrl":
			case "control":
				hotkeyModifiers |= HotkeyModifiers.Control;
				continue;
			case "alt":
				hotkeyModifiers |= HotkeyModifiers.Alt;
				continue;
			case "shift":
				hotkeyModifiers |= HotkeyModifiers.Shift;
				continue;
			case "win":
			case "windows":
				hotkeyModifiers |= HotkeyModifiers.Win;
				continue;
			}
			if (num != 0 || !KeyNames.TryGetValue(text2, out var value))
			{
				return false;
			}
			num = value;
		}
		if (num == 0 || hotkeyModifiers == HotkeyModifiers.None)
		{
			return false;
		}
		gesture = new HotkeyGesture(hotkeyModifiers, num);
		return true;
	}

	public override string ToString()
	{
		List<string> list = new List<string>();
		if (Modifiers.HasFlag(HotkeyModifiers.Control))
		{
			list.Add("Ctrl");
		}
		if (Modifiers.HasFlag(HotkeyModifiers.Alt))
		{
			list.Add("Alt");
		}
		if (Modifiers.HasFlag(HotkeyModifiers.Shift))
		{
			list.Add("Shift");
		}
		if (Modifiers.HasFlag(HotkeyModifiers.Win))
		{
			list.Add("Win");
		}
		list.Add(KeyNameLookup.TryGetValue(VirtualKey, out string value) ? value : $"0x{VirtualKey:X2}");
		return string.Join("+", list);
	}
}
