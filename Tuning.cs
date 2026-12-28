using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MelonLoader;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        class Tune
        {
            public string Label, Script, Field;
            public MelonPreferences_Entry<float> Scale; 
            public bool Found;
        }

        const float MinScale = 0.25f, MaxScale = 3f;
        readonly List<Tune> tunes = new List<Tune>();
        readonly Dictionary<(object, string), float> stockValues = new Dictionary<(object, string), float>();
        float tuneAt;
        readonly List<Action> tuneWriters = new List<Action>();
        readonly Dictionary<(object, string), float> written = new Dictionary<(object, string), float>();
        readonly HashSet<string> tuneWarned = new HashSet<string>();

        void InitTuning(MelonPreferences_Category category)
        {
            void Add(string label, string script, string field) => tunes.Add(new Tune
            {
                Label = label, Script = script, Field = field,
                Scale = category.CreateEntry("Tune_" + field, 1f)
            });
            Add("Power", "MeshInterpretter", "power");
            Add("Top Speed", "MeshInterpretter", "drivetrainMaxSpeed2");
            Add("Limiter Start", "MeshInterpretter", "drivetrainMaxSpeed1");
            Add("Launch Cap", "MeshInterpretter", "drivetrainMinSpeed");
            Add("Brake Force", "MeshInterpretter", "breakForce");
            Add("Track Drag", "MeshInterpretter", "frictionForce");
            Add("Steering Lock", "SnowmobileController", "skisMaxAngle");
            Add("Weight", "SnowmobileController", "mass");
            Add("Snow Grip", "MeshInterpretter", "coefficientOfFriction");
            Add("Paddle Height", "MeshInterpretter", "lugHeight");
            Add("Flotation", "MeshInterpretter", "snowSupportForceFactor");
        }

        List<Item> TuningRows()
        {
            var rows = new List<Item>
            {
                new Item { Name = "Reset Tuning", Button = "Reset", Select = () =>
                    {
                        foreach (var tune in tunes) tune.Scale.Value = 1f;
                        tuneAt = 0f;
                    } },
                    new Item { Name = "Engine", Value = EngineName, Adjust = SwapEngine }
            };
            foreach (var entry in tunes)
            {
                var tune = entry;
                rows.Add(new Item
                {
                    Name = tune.Label,
                    Value = () => tune.Found ? $"{tune.Scale.Value * 100f:0}%" : "--",
                         Fill = () => Mathf.InverseLerp(MinScale, MaxScale, tune.Scale.Value),
                         Adjust = d =>
                         {
                             tune.Scale.Value = Mathf.Clamp(Mathf.Round((tune.Scale.Value + d * 0.05f) * 20f) / 20f, MinScale, MaxScale);
                             tuneAt = 0f;
                         }
                });
            }
            return rows;
        }

       
        static readonly string[] EngineFields = { "power", "drivetrainMaxSpeed2", "drivetrainMaxSpeed1", "mass" };
        static readonly (string Name, float[] Scales)[] Engines =
        {
            ("Stock", new[] { 1f, 1f, 1f, 1f }),
            ("Lightweight", new[] { 0.85f, 0.95f, 0.95f, 0.85f }),
            ("Big Bore", new[] { 1.35f, 1.15f, 1.15f, 1.05f }),
            ("Turbo", new[] { 1.75f, 1.35f, 1.35f, 1.1f }),
            ("Race Monster", new[] { 2.5f, 1.8f, 1.8f, 1.15f })
        };

        Tune TuneFor(string field) => tunes.First(t => t.Field == field);

       
        int EngineIndex() => Array.FindIndex(Engines, engine =>
        EngineFields.Select((field, i) => Mathf.Abs(TuneFor(field).Scale.Value - engine.Scales[i]) < 0.01f).All(same => same));

        string EngineName()
        {
            int index = EngineIndex();
            return index < 0 ? "Custom" : Engines[index].Name;
        }

        void SwapEngine(int d)
        {
            int index = EngineIndex();
            index = index < 0 ? 0 : (index + d + Engines.Length) % Engines.Length;
            for (int i = 0; i < EngineFields.Length; i++)
                TuneFor(EngineFields[i]).Scale.Value = Engines[index].Scales[i];
            tuneAt = 0f;
        }

        static FieldInfo FieldIn(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, Fields | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }

       
        void TuningUpdate()
        {
            if (Time.unscaledTime < tuneAt) return;
            tuneAt = Time.unscaledTime + 0.5f;
            bool changed = tunes.Any(t => t.Scale.Value != 1f);
            if (!menuOpen && !changed && stockValues.Count == 0) return;
            var sled = FindSled();
            if (sled == null) return;
            var scripts = sled.root.GetComponentsInChildren<MonoBehaviour>(true).Where(m => m != null).ToArray();
            tuneWriters.Clear();
            foreach (var tune in tunes)
            {
                float scale = tune.Scale.Value;
                if (tune.Field == "mass")
                {
                    
                    var body = SledBodies().OrderByDescending(b => stockValues.TryGetValue((b, "mass"), out float m) ? m : b.mass).FirstOrDefault();
                    tune.Found = body != null;
                    if (body != null) Apply(body, tune.Field, scale, () => body.mass, v => body.mass = v);
                }
                else
                {
                    var (owner, field) = FindValue(scripts, tune.Script, tune.Field);
                    tune.Found = field != null;
                    if (tune.Found) Apply(owner, tune.Field, scale, () => (float)field.GetValue(owner), v => field.SetValue(owner, v));
                }
                if (!tune.Found && tuneWarned.Add(tune.Field))
                    LoggerInstance.Warning($"Tuning: {tune.Field} not found. Sled scripts: {string.Join(", ", scripts.Select(m => m.GetType().Name).Distinct())}");
            }
        }

       
        static (object, FieldInfo) FindValue(MonoBehaviour[] scripts, string preferred, string name)
        {
            var ordered = scripts.OrderByDescending(m => m.GetType().Name == preferred).ToArray();
            foreach (var script in ordered)
            {
                var field = FieldIn(script.GetType(), name);
                if (field != null && field.FieldType == typeof(float)) return (script, field);
            }
            foreach (var script in ordered)
                for (var type = script.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
                    foreach (var link in type.GetFields(Fields | BindingFlags.DeclaredOnly))
                    {
                        if (!link.FieldType.IsClass || link.FieldType.Assembly != script.GetType().Assembly) continue;
                        var target = link.GetValue(script);
                        if (target == null) continue;
                        var field = FieldIn(target.GetType(), name);
                        if (field != null && field.FieldType == typeof(float)) return (target, field);
                    }
                    return (null, null);
        }

       
        void TuningWrite()
        {
            foreach (var write in tuneWriters) write();
        }

        void Apply(object owner, string name, float scale, Func<float> get, Action<float> set)
        {
            var key = (owner, name);
            if (!stockValues.TryGetValue(key, out float stock))
            {
                if (scale == 1f) return; 
                stockValues[key] = stock = get();
            }
            float wanted = stock * scale;
            if (!written.TryGetValue(key, out float last) || last != wanted)
                LoggerInstance.Msg($"Tuning {name}: stock {stock}, now {wanted}");
            written[key] = wanted;
            set(wanted);
            tuneWriters.Add(() =>
            {
                if (owner is UnityEngine.Object thing && thing == null) return;
                if (get() == wanted) return;
                if (tuneWarned.Add("over " + name)) LoggerInstance.Msg($"Tuning {name}: the game is overwriting this value");
                set(wanted);
            });
        }
    }
}
