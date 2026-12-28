using System;
using System.Collections.Generic;
using MelonLoader;

namespace WaypointTeleport
{
    public partial class Mod
    {
        readonly List<Action> settingStores = new List<Action>();
        void Keep<T>(MelonPreferences_Category category, string key, Func<T> get, Action<T> set)
        {
            var entry = category.CreateEntry(key, get());
            set(entry.Value);
            settingStores.Add(() => entry.Value = get());
        }

        void InitSavedSettings(MelonPreferences_Category category)
        {
            Keep(category, "RainbowHeadlight", () => rainbowLight, v => rainbowLight = v);
            Keep(category, "Underglow", () => glowOn, v => glowOn = v);
            Keep(category, "UnderglowRainbow", () => glowRainbow, v => glowRainbow = v);
            Keep(category, "UnderglowRed", () => glowRed, v => glowRed = v);
            Keep(category, "UnderglowGreen", () => glowGreen, v => glowGreen = v);
            Keep(category, "UnderglowBlue", () => glowBlue, v => glowBlue = v);
            Keep(category, "UnderglowBrightness", () => glowBrightness, v => glowBrightness = v);
            Keep(category, "FlySpeed", () => flySpeed, v => flySpeed = v);
            Keep(category, "DriveOnWater", () => waterOn, v => waterOn = v);
            Keep(category, "Fuel", () => fuelMode, v => fuelMode = v);
            Keep(category, "Gravity", () => gravityBackAt > 0f ? gravityBefore : gravity, SetGravity);
        }

        void StoreSettings()
        {
            foreach (var store in settingStores) store();
        }

        public override void OnApplicationQuit()
        {
            StoreSettings();
            MelonPreferences.Save();
        }
    }
}
