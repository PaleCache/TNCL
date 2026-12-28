using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
      
        void SoundDumpUpdate()
        {
            if (!Pressed(0x76)) return;
            try
            {
                var report = new StringBuilder();
                var sleds = Resources.FindObjectsOfTypeAll<MonoBehaviour>()
                .Where(m => m != null && m.GetType().Name == "SnowmobileController").ToArray();
                var mine = FindSled();
                report.AppendLine($"Sleds loaded: {sleds.Length}");
                foreach (var sled in sleds)
                {
                    var root = sled.transform.root;
                    report.AppendLine($"\n=== {root.name} / {sled.name} mine={mine != null && sled.transform == mine} inScene={sled.gameObject.scene.isLoaded}");
                    foreach (var part in sled.transform.GetComponentsInChildren<Component>(true))
                    {
                        if (part == null || part is Transform) continue;
                        var lines = new List<string>();
                        DescribeSound(part, lines, "  ", 0);
                        if (lines.Count == 0 && !SoundWord(part.GetType().FullName)) continue;
                        report.AppendLine($"{PathOf(part.transform)} [{part.GetType().FullName}]");
                        foreach (var line in lines) report.AppendLine(line);
                    }
                }
                var file = Path.Combine(Application.persistentDataPath, "TNCL_sounds.txt");
                File.WriteAllText(file, report.ToString());
                LoggerInstance.Msg($"Sound report saved to {file}");
            }
            catch (Exception e) { LoggerInstance.Warning($"Sound report failed: {e}"); }
        }

        static bool SoundWord(string text) => new[] { "AK.", "Ak", "Audio", "Sound", "Engine", "Wwise" }
        .Any(word => text.IndexOf(word, StringComparison.Ordinal) >= 0);

       
        static void DescribeSound(object owner, List<string> lines, string indent, int depth)
        {
            for (var type = owner.GetType(); type != null && type.Assembly.GetName().Name.StartsWith("Assembly-CSharp"); type = type.BaseType)
                foreach (var field in type.GetFields(Fields | BindingFlags.DeclaredOnly))
                {
                    var value = field.GetValue(owner);
                    if (value == null) continue;
                    var items = value is IList list ? list.Cast<object>().Take(12).ToArray() : new[] { value };
                    foreach (var item in items)
                    {
                        if (item == null) continue;
                        var kind = item.GetType();
                        if (SoundWord(kind.FullName) || SoundWord(field.Name))
                            lines.Add($"{indent}{field.Name} : {kind.FullName} = {SoundName(item)}");
                        if (depth < 2 && kind.IsClass && kind.Assembly.GetName().Name.StartsWith("Assembly-CSharp") && !(item is Component))
                        {
                            var inner = new List<string>();
                            DescribeSound(item, inner, indent + "  ", depth + 1);
                            if (inner.Count == 0) continue;
                            lines.Add($"{indent}{field.Name} ({kind.Name})");
                            lines.AddRange(inner);
                        }
                    }
                }
        }

        static string SoundName(object item)
        {
            try { return item.GetType().GetProperty("Name")?.GetValue(item) as string ?? item.ToString(); }
            catch (Exception e) { return e.Message; }
        }
    }
}
