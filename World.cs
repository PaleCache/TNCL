using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        MonoBehaviour snowControl, weatherControl;
        object clockOwner;
        FieldInfo clockField;
        float worldFindAt;
        int snowPick = -1, weatherPick = -1;
        bool worldLogged;
        void FindWorld()
        {
            bool clockLost = clockOwner == null || (clockOwner is UnityEngine.Object o && o == null);
            if (snowControl != null && weatherControl != null && !clockLost) return;
            if (Time.unscaledTime < worldFindAt) return;
            worldFindAt = Time.unscaledTime + 1f;
            var scripts = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>();
            snowControl = scripts.FirstOrDefault(m => m.GetType().Name == "SnowConditionController");
            weatherControl = scripts.FirstOrDefault(m => m.GetType().Name == "WeatherManager");
            clockOwner = scripts.FirstOrDefault(m => m.GetType().Name == "TimeController");
            clockField = clockOwner == null ? null : FieldIn(clockOwner.GetType(), "IHIAGDEPMBF");
            if (worldLogged || weatherControl == null) return;
            worldLogged = true;
            LogMethods(snowControl, "SnowCondition");
            LogMethods(weatherControl, "Forecast");
        }

        void LogMethods(MonoBehaviour script, string word)
        {
            if (script == null) return;
            foreach (var m in script.GetType().GetMethods(Fields).Where(m => m.Name.Contains(word)))
                LoggerInstance.Msg($"WORLD {m.ReturnType.Name} {m.Name}({string.Join(", ", m.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})");
        }

        List<Item> WorldRows() => new List<Item>
        {
            new Item { Name = "Snow", Value = SnowLabel, Adjust = ChangeSnow },
            new Item { Name = "Weather", Value = WeatherLabel, Adjust = ChangeWeather },
            new Item { Name = "Time of Day", Value = TimeLabel, Adjust = ChangeTime },
            new Item { Name = "Fuel", Value = () => FuelNames[fuelMode], Adjust = ChangeFuel },
            new Item { Name = "Drive on Water", On = () => waterOn, Select = ToggleWater,
                Adjust = d => { if (waterOn != d < 0) ToggleWater(); } },
                new Item { Name = "Chaos Mode", On = () => chaosOn, Select = ToggleChaos,
                    Adjust = d => { if (chaosOn != d < 0) ToggleChaos(); } }
        };



        static readonly string[] FuelNames = { "Game", "On", "Off" };
        static int fuelMode;
        bool fuelPatched;
        float fuelAt;
        Type fuelType;
        static void FuelAmount(ref float __result)
        {
            if (fuelMode == 2) __result = 0f;
            else if (fuelMode == 1 && __result <= 0f) __result = 1f;
        }

        void ChangeFuel(int d)
        {
            fuelMode = (fuelMode + d + FuelNames.Length) % FuelNames.Length;
            fuelAt = 0f;
            FuelUpdate();
        }

 
        void FuelUpdate()
        {
            if ((!fuelPatched && fuelMode == 0) || Time.unscaledTime < fuelAt) return;
            fuelAt = Time.unscaledTime + 1f;
            try
            {
                if (fuelType == null)
                    fuelType = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("FuelManager")).FirstOrDefault(t => t != null);
                if (fuelType == null) return;
                if (!fuelPatched)
                {
                    var rate = fuelType.GetMethod("HHCPHHLPADO", Fields);
                    if (rate == null) throw new MissingMethodException("fuel rate not found (did the game update?)");
                    var postfix = new HarmonyMethod(typeof(Mod).GetMethod(nameof(FuelAmount), BindingFlags.Static | BindingFlags.NonPublic));
                    HarmonyInstance.Patch(rate, postfix: postfix);
                    fuelPatched = true;
                }
                var manager = UnityEngine.Object.FindObjectOfType(fuelType);
                if (manager != null) Run(manager, "RefreshFuelUsage");
            }
            catch (Exception e)
            {
                fuelAt = float.MaxValue;
                LoggerInstance.Warning($"Fuel setting failed: {e}");
            }
        }

       

        MethodInfo SnowSetter() => snowControl?.GetType().GetMethods(Fields)
        .FirstOrDefault(m => m.Name == "SetSnowCondition" && m.GetParameters().Length > 0);

        string SnowLabel()
        {
            FindWorld();
            if (snowControl == null) return "--";
            var type = SnowSetter()?.GetParameters()[0].ParameterType;
            if (type != null && type.IsEnum)
                return snowPick < 0 ? "Game" : Enum.GetNames(type)[snowPick];
            var field = FieldIn(snowControl.GetType(), "snowHardness");
            return field == null ? "--" : $"{(float)field.GetValue(snowControl) * 100f:0}% hard";
        }

        void ChangeSnow(int d)
        {
            FindWorld();
            if (snowControl == null) return;
            try
            {
                var setter = SnowSetter();
                var type = setter?.GetParameters()[0].ParameterType;
                var field = FieldIn(snowControl.GetType(), "snowHardness");
                if (type != null && type.IsEnum)
                {
                    var values = Enum.GetValues(type);
                    snowPick = snowPick < 0 ? 0 : (snowPick + d + values.Length) % values.Length;
                    Call(snowControl, setter, values.GetValue(snowPick));
                }
                else if (field != null)
                {
                    float hardness = Mathf.Clamp01((float)field.GetValue(snowControl) + d * 0.1f);
                    if (type == typeof(float)) Call(snowControl, setter, hardness);
                    field.SetValue(snowControl, hardness);
                }
                if (field != null) heldSnow = (float)field.GetValue(snowControl);
                LoggerInstance.Msg($"WORLD snow set to {SnowLabel()}, hardness {field?.GetValue(snowControl)}");
            }
            catch (Exception e) { LoggerInstance.Warning($"WORLD snow failed: {e}"); }
        }

       
        static object Call(object target, MethodInfo method, object first)
        {
            var args = method.GetParameters().Select((p, i) => i == 0 ? first : Filler(p)).ToArray();
            return method.Invoke(target, args);
        }

        static object Filler(ParameterInfo p)
        {
            if (p.HasDefaultValue) return p.DefaultValue;
            return p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null;
        }

        float? heldSnow;
        float snowHoldAt;
        PropertyInfo multiplayer;
        void SnowHold()
        {
            if (heldSnow == null || Time.unscaledTime < snowHoldAt) return;
            snowHoldAt = Time.unscaledTime + 1f;
            if (multiplayer == null)
                multiplayer = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("NetClient")).FirstOrDefault(t => t != null)?
                .GetProperty("IsMultiplayer", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (multiplayer == null || !(bool)multiplayer.GetValue(null)) return;
            FindWorld();
            if (snowControl == null) return;
            var field = FieldIn(snowControl.GetType(), "snowHardness");
            if (field == null || Mathf.Abs((float)field.GetValue(snowControl) - heldSnow.Value) < 0.001f) return;
            field.SetValue(snowControl, heldSnow.Value);
        }


        Array Setups() => weatherControl == null ? null
        : FieldIn(weatherControl.GetType(), "setupsInitial")?.GetValue(weatherControl) as Array;

        static string SetupName(object setup) => setup is UnityEngine.Object o ? o.name
        : Get(setup, "name") as string ?? Get(setup, "Name") as string;

        string WeatherLabel()
        {
            FindWorld();
            var setups = Setups();
            if (setups == null || setups.Length == 0) return "--";
            if (weatherPick < 0 || weatherPick >= setups.Length) return "Game";
            return SetupName(setups.GetValue(weatherPick)) ?? $"Type {weatherPick + 1}";
        }

        void ChangeWeather(int d)
        {
            FindWorld();
            var setups = Setups();
            if (setups == null || setups.Length == 0) return;
            weatherPick = weatherPick < 0 ? 0 : (weatherPick + d + setups.Length) % setups.Length;
            var setup = setups.GetValue(weatherPick);
            var type = weatherControl.GetType();
            var names = new[] { "CreateFixedForecast", "CreateForecastForIndex", "CreateForecastForSetupName" };
            foreach (var method in names.SelectMany(n => type.GetMethods(Fields).Where(m => m.Name == n)))
            {
                var parameters = method.GetParameters();
                if (parameters.Length == 0) continue;
                var wanted = parameters[0].ParameterType;
                object first = wanted == typeof(int) ? weatherPick
                : wanted == typeof(string) ? SetupName(setup)
                : wanted.IsInstanceOfType(setup) ? setup : null;
                if (first == null) continue;
                try
                {
                    var forecast = Call(weatherControl, method, first);
                    ApplyForecast(forecast);
                    LoggerInstance.Msg($"WORLD weather {WeatherLabel()} using {method}");
                    return;
                }
                catch (Exception e) { LoggerInstance.Warning($"WORLD {method.Name} failed: {e}"); }
            }
            LoggerInstance.Warning("WORLD no usable weather method found");
        }

        object heldForecast;
        float forecastHoldAt;
        static object Run(object target, string name)
        {
            for (var type = target?.GetType(); type != null; type = type.BaseType)
            {
                var method = type.GetMethod(name, Fields | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                if (method != null) return method.Invoke(target, null);
            }
            throw new MissingMethodException($"{name} not found (did the game update?)");
        }

      
        object ForecastSource()
        {
            var type = weatherControl.GetType();
            var shown = FieldIn(type, "Forecast")?.GetValue(weatherControl);
            var layer = Run(shown, "KGIPJMNFFKD"); 
            return layer == null ? FieldIn(type, "PKHKDEBJOHN")?.GetValue(weatherControl)
            : FieldIn(layer.GetType(), "LPPEJFDOPLF")?.GetValue(layer);
        }

        static void SetForecast(object holder, object forecast)
        {
            var setter = holder?.GetType().GetMethod("ALDECJNAILK", Fields, null, new[] { forecast.GetType() }, null);
            if (setter == null) throw new MissingMethodException("forecast setter not found (did the game update?)");
            setter.Invoke(holder, new[] { forecast });
        }

        void ApplyForecast(object forecast)
        {
            if (forecast == null) return;
            SetForecast(ForecastSource(), forecast);
            heldForecast = forecast;
        }

     
        void WorldHold()
        {
            FuelUpdate();
            SnowHold();
            if (heldForecast == null || weatherControl == null || Time.unscaledTime < forecastHoldAt) return;
            forecastHoldAt = Time.unscaledTime + 1f;
            try
            {
                var client = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()
                .FirstOrDefault(m => m.GetType().Name == "NetClientGameplayController");
                if (client == null) return;
                var source = ForecastSource();
                if (source != FieldIn(client.GetType(), "weatherFromHost")?.GetValue(client)) return;
                if (Run(source, "MIPBCIOFMGL") != heldForecast) SetForecast(source, heldForecast);
            }
            catch (Exception e)
            {
                heldForecast = null;
                LoggerInstance.Warning($"WORLD weather hold failed: {e}");
            }
        }

    

        object Clock() => clockField == null ? null : clockField.GetValue(clockOwner);

        static float ClockHours(object clock) =>
        (float)clock.GetType().GetMethod("CLBOJNJLNGI", Fields, null, Type.EmptyTypes, null).Invoke(clock, null);

        string TimeLabel()
        {
            FindWorld();
            var clock = Clock();
            if (clock == null) return "--";
            int minutes = Mathf.RoundToInt(ClockHours(clock) * 60f) % 1440;
            return $"{minutes / 60:00}:{minutes % 60:00}";
        }

        void ChangeTime(int d)
        {
            FindWorld();
            var clock = Clock();
            if (clock == null) return;
            try
            {
                float hours = Mathf.Repeat(ClockHours(clock) + d * 0.5f, 24f);
                clock.GetType().GetMethod("JBGLMNOHFBG", Fields, null, new[] { typeof(float), typeof(bool) }, null)
                .Invoke(clock, new object[] { hours, false });
                LoggerInstance.Msg($"WORLD time set to {TimeLabel()}");
            }
            catch (Exception e) { LoggerInstance.Warning($"WORLD time failed: {e}"); }
        }
    }
}
