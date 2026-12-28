using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;

namespace WaypointTeleport
{
    public partial class Mod
    {
        const float BoostTopSpeed = 70f;
        static readonly float[] BoostPower = { 8f, 15f, 25f };
        static readonly string[] BoostNames = { "Mild", "Strong", "Insane" };

        static MelonPreferences_Entry<bool> boostOn, seatbeltOn;
        static MelonPreferences_Entry<int> boostLevel;
        Transform boostSled;
        bool boostWasDown, seatbeltPatched;
        float patchAt;

        const float JumpLevelTime = 0.6f;
        static readonly float[] JumpPower = { 4f, 7f, 11f };
        static readonly string[] JumpNames = { "Low", "Normal", "High" };
        static MelonPreferences_Entry<int> jumpLevel;
        int JumpStrength => Mathf.Clamp(jumpLevel.Value, 0, JumpPower.Length - 1);
        const uint MoveSound = 1323296857, SelectSound = 2306451353, BackSound = 2298054218;
        MethodInfo postEvent;
        GameObject soundSource;
        float levelUntil;
        Transform jumpSled;
        static readonly float[] GravityScale = { 1f, 0.5f, 0.17f };
        static readonly string[] GravityNames = { "Normal", "Low", "Moon" };
        int gravity;
        Vector3 normalGravity;

        static MelonPreferences_Entry<int> fovOffset;
        static Camera fovCamera;
        static float gameFov, wideFov;
        bool fovPatched;
        MelonPreferences_Entry<string> jumpCombo, stopCombo;
        bool jumpWasHeld, stopWasHeld;

        static MelonPreferences_Entry<bool> lightOn;
        static MelonPreferences_Entry<int> lightRed, lightGreen, lightBlue;
        bool rainbowLight;
        readonly Dictionary<Light, Color> originalColors = new Dictionary<Light, Color>();
        Light[] headlights = new Light[0];
        float findLightsAt;

        MelonPreferences_Entry<bool> keyCheckpoint, keyMarker, keyNudge, keyNoClip, keyJump, keyStop;

        static string KeyName(string combo) => combo.Replace("LeftStick", "L3").Replace("RightStick", "R3")
        .Replace("LB", "L1").Replace("RB", "R1").Replace("Dpad", "");

        int Level => Mathf.Clamp(boostLevel.Value, 0, BoostPower.Length - 1);

        void InitExtras(MelonPreferences_Category category)
        {
            boostOn = category.CreateEntry("Boost", false);
            boostLevel = category.CreateEntry("BoostLevel", 1);
            seatbeltOn = category.CreateEntry("Seatbelt", false);
            fovOffset = category.CreateEntry("FovOffset", 0);
            jumpCombo = category.CreateEntry("JumpButtons", "RB+A");
            stopCombo = category.CreateEntry("QuickStopButton", "RightStick");
            normalGravity = Physics.gravity;
            jumpLevel = category.CreateEntry("JumpLevel", 1);
            keyCheckpoint = category.CreateEntry("HotkeyCheckpoint", true);
            keyMarker = category.CreateEntry("HotkeyMarker", true);
            keyNudge = category.CreateEntry("HotkeyNudge", true);
            keyNoClip = category.CreateEntry("HotkeyNoClip", true);
            keyJump = category.CreateEntry("HotkeyJump", true);
            keyStop = category.CreateEntry("HotkeyQuickStop", true);
            lightOn = category.CreateEntry("HeadlightColor", false);
            lightRed = category.CreateEntry("HeadlightRed", 255);
            lightGreen = category.CreateEntry("HeadlightGreen", 255);
            lightBlue = category.CreateEntry("HeadlightBlue", 255);


            RenderPipelineManager.beginCameraRendering += (context, camera) => ApplyFov(camera);
            Camera.onPreCull += ApplyFov;
        }



        static void ApplyFov(Camera camera)
        {
            if (camera == null || camera != Camera.main) return;
            if (camera != fovCamera || !Mathf.Approximately(camera.fieldOfView, wideFov)) gameFov = camera.fieldOfView;
            fovCamera = camera;
            wideFov = fovOffset.Value == 0 ? gameFov : Mathf.Clamp(gameFov + fovOffset.Value, 30f, 140f);
            camera.fieldOfView = wideFov;
        }

        static void AfterCameraUpdate()
        {
            ApplyFov(Camera.main);
            PlaceSpectateCamera();
        }

        void PatchFov()
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            var types = new[] { "CameraOptionsApplier", "VirtualCameraManager", "CameraAmbianceController", "SnowmobilePriorityController" }
            .Select(name => assemblies.Select(a => a.GetType(name)).FirstOrDefault(t => t != null))
            .Where(t => t != null).ToArray();
            if (types.Length == 0) return;
            fovPatched = true;
            var postfix = new HarmonyMethod(typeof(Mod).GetMethod(nameof(AfterCameraUpdate), BindingFlags.Static | BindingFlags.NonPublic));
            int hooked = 0;
            foreach (var type in types)
                foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType != typeof(void) || method.GetParameters().Length != 0 || method.IsGenericMethod) continue;
                    try { HarmonyInstance.Patch(method, postfix: postfix); hooked++; }
                    catch (Exception ex) { LoggerInstance.Warning($"FOV hook {type.Name}.{method.Name} failed: {ex.Message}"); }
                }
                LoggerInstance.Msg($"FOV hooks: {hooked}");
        }

        void PlaySound(uint sound)
        {
            try { PostSound(sound); }
            catch (Exception e) { LoggerInstance.Warning($"Menu sound failed: {e}"); }
        }

        void PostSound(uint sound)
        {
            if (postEvent == null)
                postEvent = AppDomain.CurrentDomain.GetAssemblies()
                .Select(x => x.GetType("AkUnitySoundEngine") ?? x.GetType("AkSoundEngine"))
                .FirstOrDefault(t => t != null)?
                .GetMethod("PostEvent", new[] { typeof(uint), typeof(GameObject) });
            if (soundSource == null) soundSource = GameObject.Find("AudioManagerWwise");
            if (postEvent != null && soundSource != null) postEvent.Invoke(null, new object[] { sound, soundSource });
        }

        void HeadlightUpdate()
        {
            if (!lightOn.Value)
            {

                foreach (var pair in originalColors)
                    if (pair.Key != null) pair.Key.color = pair.Value;
                    originalColors.Clear();
                return;
            }

            if (Time.unscaledTime >= findLightsAt)
            {
                findLightsAt = Time.unscaledTime + 1f;
                var sled = FindSled();
                headlights = sled == null ? new Light[0] : sled.root.GetComponentsInChildren<Light>(true)
                .Where(l => l.name.IndexOf("Break", StringComparison.OrdinalIgnoreCase) < 0 &&
                l.name.IndexOf("Brake", StringComparison.OrdinalIgnoreCase) < 0).ToArray();
                foreach (var light in headlights)
                    if (!originalColors.ContainsKey(light))
                    {
                        originalColors[light] = light.color;
                        LoggerInstance.Msg($"Headlight found: {PathOf(light.transform)} ({light.type})");
                    }
            }
            var color = rainbowLight ? Color.HSVToRGB(Mathf.Repeat(Time.time * 0.25f, 1f), 1f, 1f)
            : new Color(lightRed.Value / 255f, lightGreen.Value / 255f, lightBlue.Value / 255f);
            foreach (var light in headlights)
                if (light != null) light.color = color;
        }

        void SetGravity(int level)
        {
            level = Mathf.Clamp(level, 0, GravityScale.Length - 1);
            if (level == gravity) return;
            gravity = level;
            Physics.gravity = normalGravity * GravityScale[gravity];
        }

        static Rigidbody[] SledBodies()
        {
            var sled = FindSled();
            if (sled == null) return new Rigidbody[0];
            return sled.root.GetComponentsInChildren<Rigidbody>().Where(b => !b.isKinematic).ToArray();
        }

        void Jump()
        {
            jumpSled = FindSled();
            if (jumpSled == null) return;
            levelUntil = Time.time + JumpLevelTime;
            foreach (var body in SledBodies())
                body.AddForce(Vector3.up * JumpPower[JumpStrength], ForceMode.VelocityChange);
        }


        void LevelJump()
        {
            if (jumpSled == null || noClip || Time.time > levelUntil) return;
            var side = jumpSled.right;
            foreach (var body in jumpSled.root.GetComponentsInChildren<Rigidbody>())
                if (!body.isKinematic)
                    body.angularVelocity -= side * Vector3.Dot(body.angularVelocity, side);
        }

        void QuickStop()
        {
            foreach (var body in SledBodies())
            {
                body.velocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        void BoostInput(bool down)
        {
            if ((!seatbeltPatched || !fovPatched) && Time.unscaledTime >= patchAt)
            {
                patchAt = Time.unscaledTime + 1f;
                if (!seatbeltPatched) PatchSeatbelt();
                if (!fovPatched) PatchFov();
            }
            if (boostOn.Value && down && (!boostWasDown || boostSled == null))
                boostSled = FindSled();
            boostWasDown = down;
        }

        public override void OnFixedUpdate()
        {
            TuningWrite();
            TrickStep();
            WaterStep();
            LevelJump();
            if (!boostOn.Value || noClip || !boostWasDown || boostSled == null) return;
            var push = boostSled.forward * BoostPower[Level];
            foreach (var body in boostSled.root.GetComponentsInChildren<Rigidbody>())
                if (!body.isKinematic && Vector3.Dot(body.velocity, boostSled.forward) < BoostTopSpeed)
                    body.AddForce(push, ForceMode.Acceleration);
        }


        void PatchSeatbelt()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("RagDollManager")).FirstOrDefault(t => t != null);
            if (type == null) return;
            seatbeltPatched = true;
            var prefix = new HarmonyMethod(typeof(Mod).GetMethod(nameof(BlockRagdoll), BindingFlags.Static | BindingFlags.NonPublic));
            int hooked = 0;
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                var args = method.GetParameters();
                if ((args.Length != 1 && args.Length != 3) || args[0].ParameterType != typeof(bool)) continue;
                try { HarmonyInstance.Patch(method, prefix: prefix); hooked++; }
                catch (Exception e) { LoggerInstance.Warning($"Seatbelt hook {method.Name} failed: {e.Message}"); }
            }
            LoggerInstance.Msg($"Seatbelt hooks: {hooked}");
        }


        static bool BlockRagdoll(Component __instance, bool __0)
        {
            if (!__0 || !seatbeltOn.Value) return true;
            var sled = FindSled();
            return sled == null || __instance.transform.root != sled.root;
        }
    }
}
