using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        bool glowOn;
        bool glowRainbow = true;
        int glowRed = 255, glowGreen = 0, glowBlue = 150;
        float glowBrightness = 0.2f;
        Light[] glow;
        Transform funSled;
        float funFindAt;
        const float ChaosEvery = 6f;
        bool chaosOn;
        float chaosAt, gravityBackAt, chaosTextUntil;
        int gravityBefore;
        string chaosText;

        Item GlowChannel(string name, Func<int> get, Action<int> set) => new Item
        {
            Name = name, Value = () => $"{get()}", Fill = () => get() / 255f,
            Adjust = d =>
            {
                set(Mathf.Clamp(get() + d * 15, 0, 255));
                glowRainbow = false;
                glowOn = true;
            }
        };

        void ToggleGlowRainbow()
        {
            glowRainbow = !glowRainbow;
            if (glowRainbow) glowOn = true;
        }

        List<Item> SledFunRows() => new List<Item>
        {
            new Item { Name = "Underglow", On = () => glowOn, Select = () => glowOn = !glowOn, Adjust = d => glowOn = d < 0 },
            new Item { Name = "Glow Rainbow", On = () => glowRainbow, Select = ToggleGlowRainbow,
                Adjust = d => { if (glowRainbow != d < 0) ToggleGlowRainbow(); } },
                GlowChannel("Glow Red", () => glowRed, v => glowRed = v),
                GlowChannel("Glow Green", () => glowGreen, v => glowGreen = v),
                GlowChannel("Glow Blue", () => glowBlue, v => glowBlue = v),
                new Item { Name = "Glow Brightness", Value = () => $"{glowBrightness * 100f:0}%", Fill = () => Mathf.InverseLerp(0.05f, 1f, glowBrightness),
                Adjust = d =>
                {
                    glowBrightness = Mathf.Clamp(glowBrightness + d * 0.05f, 0.05f, 1f);
                    glowOn = true;
                } }
        };

        void FunUpdate()
        {
            if (Time.unscaledTime >= funFindAt)
            {
                funFindAt = Time.unscaledTime + 0.5f;
                funSled = FindSled();
            }
            UpdateGlow();
            SledSoundUpdate();
            UpdateChaos();
        }

        void UpdateGlow()
        {
            if (!glowOn || funSled == null)
            {
                if (glow != null)
                    foreach (var light in glow)
                        if (light != null) light.enabled = false;
                        return;
            }
            if (glow == null || glow[0] == null)
            {
                glow = new Light[4];
                for (int i = 0; i < glow.Length; i++)
                {
                    var holder = new GameObject("TNCL Underglow");
                    UnityEngine.Object.DontDestroyOnLoad(holder);
                    glow[i] = holder.AddComponent<Light>();
                    glow[i].type = LightType.Point;
                    glow[i].shadows = LightShadows.None;
                }
            }
            for (int i = 0; i < glow.Length; i++)
            {
                var offset = new Vector3(i % 2 == 0 ? -0.5f : 0.5f, 0.1f, i < 2 ? 0.8f : -0.8f);
                glow[i].transform.position = funSled.position + funSled.rotation * offset;
                glow[i].color = glowRainbow ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.25f + i * 0.25f, 1f), 1f, 1f)
                : new Color(glowRed / 255f, glowGreen / 255f, glowBlue / 255f);
                glow[i].range = 1.5f;
                glow[i].intensity = 2f * glowBrightness;
                glow[i].enabled = true;
            }
        }

        void ToggleChaos()
        {
            chaosOn = !chaosOn;
            chaosAt = Time.time + 2f;
            if (!chaosOn) EndChaosGravity();
        }

        void EndChaosGravity()
        {
            if (gravityBackAt > 0f) SetGravity(gravityBefore);
            gravityBackAt = 0f;
        }

        void UpdateChaos()
        {
            if (gravityBackAt > 0f && Time.time >= gravityBackAt) EndChaosGravity();
            if (!chaosOn || menuOpen || noClip || funSled == null || Time.time < chaosAt) return;
            chaosAt = Time.time + ChaosEvery;
            switch (UnityEngine.Random.Range(0, 9))
            {
                case 0: chaosText = "LAUNCH!"; Jump(); break;
                case 1: chaosText = "BACKFLIP!"; Backflip(); break;
                case 2: chaosText = "FRONTFLIP!"; Frontflip(); break;
                case 3: chaosText = "BARREL ROLL!"; BarrelRoll(); break;
                case 4: chaosText = "TURBO!"; Shove(funSled.forward * 20f); break;
                case 5: chaosText = "SIDE SWIPE!"; Shove(funSled.right * (UnityEngine.Random.value < 0.5f ? -10f : 10f) + Vector3.up * 3f); break;
                case 6: chaosText = "FULL STOP!"; QuickStop(); break;
                case 7: chaosText = "DANCE PARTY!"; DanceParty(); break;
                default:
                    chaosText = "MOON GRAVITY!";
                    if (gravityBackAt == 0f) gravityBefore = gravity;
                    SetGravity(2);
                gravityBackAt = Time.time + ChaosEvery - 1f;
                break;
            }
            chaosTextUntil = Time.time + 2f;
        }

        static void Shove(Vector3 change)
        {
            foreach (var body in SledBodies())
                body.AddForce(change, ForceMode.VelocityChange);
        }

        void DrawChaos()
        {
            if (!chaosOn || menuOpen || Time.time >= chaosTextUntil) return;
            LoadFonts();
            float s = Screen.height / 1080f;
            Write(new Rect(0f, 150f * s, Screen.width, 60f * s), chaosText, titleFont, 48f * s, Yellow, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
        }
    }
}
