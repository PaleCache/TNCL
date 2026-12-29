using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using MelonLoader;
using UnityEngine;

namespace WaypointTeleport
{

    static class RainbowName
    {
        
        const string PlainTag = "<b>"; 
        const int MaxBytes = 29;
        public static bool HasTag(string text) => text != null &&
            (text.EndsWith(PlainTag) || Regex.IsMatch(text, "<#(?=[0-9]*[A-F])[0-9A-F]{3}>"));          
        static readonly string[] PresetNames = { "Pink + baby blue", "Rainbow", "Red + white", "Green + purple",
            "Ice", "Fire", "Sunset", "Ocean", "Gold", "Toxic", "Purple + pink", "Red + black",
            "Red", "Blue", "Green", "Pink" };
            static readonly string[][] Presets =
            {
                new[] { "f8c", "8cf" },
                new[] { "f00", "f80", "ff0", "0f0", "0ff", "08f", "f0f" },
                new[] { "f00", "fff" },
                new[] { "0f0", "a0f" },
                new[] { "fff", "8ef", "08f" },
                new[] { "f00", "f80", "ff0" },
                new[] { "f80", "f48", "a0f" },
                new[] { "0fc", "0af", "05f" },
                new[] { "fd0", "fff" },
                new[] { "8f0", "ff0" },
                new[] { "a0f", "f8c" },
                new[] { "f00", "333" },
                new[] { "f00" },
                new[] { "08f" },
                new[] { "0f0" },
                new[] { "f6b" }
            };
            static MelonPreferences_Entry<int> preset;
            static int Index => Mathf.Clamp(preset.Value, 0, Presets.Length - 1);
            static string[] Colors => Presets[Index];
            public static string PresetName => PresetNames[Index];
            public static void CyclePreset(int step) => preset.Value = (Index + step + Presets.Length) % Presets.Length;
            public static bool Enabled { get => enabled.Value; set => enabled.Value = value; }
            const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

            static MelonPreferences_Entry<bool> enabled;
            static float nextTry;
            static HarmonyLib.Harmony harmony;
            static bool patched;

            public static void Init(MelonPreferences_Category category, HarmonyLib.Harmony instance)
            {
                harmony = instance;
                enabled = category.CreateEntry("RainbowNameEnabled", true);
                preset = category.CreateEntry("RainbowNamePreset", 0);
            }

            static string Colorize(string name)
            {
                while (Encoding.UTF8.GetByteCount(name) > MaxBytes - 6) name = name.Substring(0, name.Length - 1);
                int count = Mathf.Min(name.Length, (MaxBytes - Encoding.UTF8.GetByteCount(name)) / 6);
                var result = new StringBuilder();
                for (int i = 0, start = 0; i < count; i++)
                {
                    int end = (i + 1) * name.Length / count;
                    if (end < name.Length && char.IsLowSurrogate(name[end])) end++;
                    if (end <= start) continue;
                   result.Append("<#").Append(Colors[i % Colors.Length].ToUpperInvariant()).Append('>').Append(name, start, end - start);
                    start = end;
                }
                return result.ToString();
            }

            public static void Update()
            {
                if (patched || Time.unscaledTime < nextTry) return;
                nextTry = Time.unscaledTime + 1f;
                var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("MDFPCAMMNPB")).FirstOrDefault(t => t != null);
                if (type == null) return;
                patched = true;
                foreach (var method in new[] { "EPOIOIPNJLN", "INDMFECHBID", "MGPBIKNOAHO", "LFEECLPOGKA" })
                {
                    try
                    {
                        harmony.Patch(type.GetMethod(method, All, null, Type.EmptyTypes, null),
                                      postfix: new HarmonyMethod(typeof(RainbowName).GetMethod(nameof(ColorIdentity), All)));
                        MelonLogger.Msg($"Rainbow name hooked: {method}");
                    }
                    catch (Exception e) { MelonLogger.Warning($"Rainbow name hook {method} failed: {e.Message}"); }
                }
            }

                static void ColorIdentity(object __result)
                {
                    var field = __result?.GetType().GetField("NIBABNKPEKH", All);
                    var name = field?.GetValue(__result) as string;
                       if (name == null || HasTag(name)) return;
                        name = Regex.Replace(name, "[<>]", "").Trim();
                        if (name.Length == 0) return;
                        if (enabled.Value) name = Colorize(name);
                        else
                        {
                            while (Encoding.UTF8.GetByteCount(name) > MaxBytes - PlainTag.Length) name = name.Substring(0, name.Length - 1);
                            name += PlainTag;
                        }
                        field.SetValue(__result, name);
                        MelonLogger.Msg($"Sending name {name}");
                    }
    }
}
