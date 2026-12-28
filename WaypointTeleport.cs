using System;
using System.Linq;
using System.Runtime.InteropServices;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: MelonInfo(typeof(WaypointTeleport.Mod), "TNCL", "0.1.0", "PaleCache")]
[assembly: MelonGame]

namespace WaypointTeleport
{
    public partial class Mod : MelonMod
    {
        static readonly string[] Keywords = { "waypoint", "checkpoint" };

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        static bool Pressed(int key) => Application.isFocused && (GetAsyncKeyState(key) & 1) != 0;

        [StructLayout(LayoutKind.Sequential)]
        struct PadState
        {
            public uint Packet;
            public ushort Buttons;
            public byte LeftTrigger, RightTrigger;
            public short LeftX, LeftY, RightX, RightY;
        }

        [DllImport("xinput1_4.dll")] static extern uint XInputGetState(uint index, out PadState state);

        enum Button
        {
            DpadUp = 0x0001, DpadDown = 0x0002, DpadLeft = 0x0004, DpadRight = 0x0008,
            Start = 0x0010, Back = 0x0020, LeftStick = 0x0040, RightStick = 0x0080,
            LB = 0x0100, RB = 0x0200, A = 0x1000, B = 0x2000, X = 0x4000, Y = 0x8000
        }

        MelonPreferences_Entry<string> raceCombo, markerCombo, forwardCombo, backCombo, noClipCombo, fasterCombo, slowerCombo;
        MelonPreferences_Entry<bool> showControls;

        public override void OnInitializeMelon()
        {
            var category = MelonPreferences.CreateCategory("WaypointTeleport");
            raceCombo = category.CreateEntry("RaceButtons", "LB+DpadLeft");
            markerCombo = category.CreateEntry("MarkerButtons", "LB+DpadRight");
            forwardCombo = category.CreateEntry("ForwardButtons", "LB+DpadUp");
            backCombo = category.CreateEntry("BackwardButtons", "LB+DpadDown");
            noClipCombo = category.CreateEntry("NoClipButtons", "RB+DpadRight");
            fasterCombo = category.CreateEntry("NoClipFasterButtons", "RB+DpadUp");
            slowerCombo = category.CreateEntry("NoClipSlowerButtons", "RB+DpadDown");
            showControls = category.CreateEntry("ShowControls", true);
            RainbowName.Init(category, HarmonyInstance);
            InitMenu(category);
            MelonPreferences.Save();
        }

        static bool Combo(string text, int now)
        {
            int mask = 0;
            foreach (var part in text.Split('+'))
            {
                if (!Enum.TryParse(part.Trim(), true, out Button button)) return false;
                mask |= (int)button;
            }
            return (now & mask) == mask;
        }

        const float RepeatDelay = 0.3f, RepeatInterval = 0.1f;
        readonly float[] repeatAt = new float[10];

        bool Repeat(int slot, bool held)
        {
            if (!held) { repeatAt[slot] = 0f; return false; }
            float time = Time.unscaledTime;
            if (time < repeatAt[slot]) return false;
            repeatAt[slot] = time + (repeatAt[slot] == 0f ? RepeatDelay : RepeatInterval);
            return true;
        }

        static bool Down(int key) => Application.isFocused && (GetAsyncKeyState(key) & 0x8000) != 0;

        readonly System.Collections.Generic.List<InputAction> blocked = new System.Collections.Generic.List<InputAction>();

        void BlockDpad(bool block)
        {
            if (block && blocked.Count == 0)
            {
                foreach (var action in InputSystem.ListEnabledActions())
                {
                    if (!action.controls.Any(c => c.path.IndexOf("/dpad", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    action.Disable();
                    blocked.Add(action);
                }
            }
            else if (!block && blocked.Count > 0)
            {
                foreach (var action in blocked) action.Enable();
                blocked.Clear();
            }
        }

        readonly System.Collections.Generic.List<InputAction> blockedBack = new System.Collections.Generic.List<InputAction>();
        void BlockBack(bool block)
        {
            if (block)
            {
                foreach (var action in InputSystem.ListEnabledActions())
                {
                    if (!action.controls.Any(c => c.path.EndsWith("/buttonEast") || c.path.EndsWith("/escape"))) continue;
                    action.Disable();
                    blockedBack.Add(action);
                }
            }
            else
            {
                foreach (var action in blockedBack) action.Enable();
                blockedBack.Clear();
            }
        }

        const float TurnSpeed = 90f;
        float flySpeed = 20f;

        bool noClip, noClipWasHeld;
        Transform flyer;
        Behaviour cameraBrain;
        float yaw;
        Vector3 move;
        float turn;
        Rigidbody[] flyBodies;
        bool[] wasKinematic, wasColliding;
        RigidbodyInterpolation[] wasInterpolating;
        readonly System.Collections.Generic.List<InputAction> frozen = new System.Collections.Generic.List<InputAction>();

        static float Stick(short value) => Mathf.Abs((int)value) < 8000 ? 0f : Mathf.Clamp(value / 32767f, -1f, 1f);

        void StartNoClip()
        {
            flyer = FindSled();
            if (flyer == null) { LoggerInstance.Warning("Sled not found"); return; }
            flyBodies = flyer.root.GetComponentsInChildren<Rigidbody>();
            wasKinematic = flyBodies.Select(b => b.isKinematic).ToArray();
            wasColliding = flyBodies.Select(b => b.detectCollisions).ToArray();
            wasInterpolating = flyBodies.Select(b => b.interpolation).ToArray();
            yaw = flyer.eulerAngles.y;
            foreach (var action in InputSystem.ListEnabledActions())
            {
                action.Disable();
                frozen.Add(action);
            }
            var main = Camera.main;
            cameraBrain = main == null ? null : main.GetComponents<Behaviour>()
            .FirstOrDefault(b => b.enabled && b.GetType().Name == "CinemachineBrain");
            if (cameraBrain != null) cameraBrain.enabled = false;
            LoggerInstance.Msg($"Camera controller paused: {cameraBrain != null}");
            noClip = true;
            LoggerInstance.Msg("No clip on");
        }

        void StopNoClip()
        {
            noClip = false;
            if (cameraBrain != null) cameraBrain.enabled = true;
            for (int i = 0; i < flyBodies.Length; i++)
            {
                var body = flyBodies[i];
                if (body == null) continue;
                body.isKinematic = wasKinematic[i];
                body.detectCollisions = wasColliding[i];
                body.interpolation = wasInterpolating[i];
                if (!body.isKinematic)
                {
                    body.velocity = Vector3.zero;
                    body.angularVelocity = Vector3.zero;
                }
            }
            foreach (var action in frozen) action.Enable();
            frozen.Clear();
            LoggerInstance.Msg("No clip off");
        }

        void Fly()
        {
            if (flyer == null) { StopNoClip(); return; }
            foreach (var body in flyBodies)
            {
                if (body == null) continue;
                body.isKinematic = true;
                body.detectCollisions = false;
                body.interpolation = RigidbodyInterpolation.None;
            }
            float time = Time.unscaledDeltaTime;
            float angle = turn * TurnSpeed * time;
            yaw += angle;
            var root = flyer.root;
            root.RotateAround(flyer.position, Vector3.up, angle);
            root.position += Quaternion.Euler(0f, yaw, 0f) * move * (flySpeed * time);
            Physics.SyncTransforms();
        }

        public override void OnLateUpdate()
        {
            HeadlightUpdate();
            WorldHold();
            FunUpdate();
            MoveSpectateCamera();
            ApplyFov(Camera.main);
            var camera = Camera.main;
            if (!noClip || flyer == null || camera == null) return;
            var facing = Quaternion.Euler(0f, yaw, 0f);
            camera.transform.position = flyer.position + facing * new Vector3(0f, 2.5f, -6f);
            camera.transform.LookAt(flyer.position + Vector3.up);
        }

        void PollControllers(bool inMenu)
        {
            bool bumperHeld = false, race = false, marker = false, forward = false, back = false, toggle = false, faster = false, slower = false, boost = false, jump = false, stop = false;
            move = Vector3.zero;
            turn = 0f;
            for (uint i = 0; i < 4; i++)
            {
                int now = XInputGetState(i, out var state) == 0 ? state.Buttons : 0;
                if (!Application.isFocused) continue;
                bumperHeld |= (now & (int)(Button.LB | Button.RB)) != 0;
                toggle |= Combo(noClipCombo.Value, now);
                boost |= (now & (int)Button.LeftStick) != 0;
                faster |= Combo(fasterCombo.Value, now);
                slower |= Combo(slowerCombo.Value, now);
                move += new Vector3(Stick(state.LeftX), (state.RightTrigger - state.LeftTrigger) / 255f, Stick(state.LeftY));
                if ((now & (int)(Button.DpadUp | Button.DpadDown | Button.DpadLeft | Button.DpadRight)) == 0)
                    turn += ((now & (int)Button.RB) != 0 ? 1f : 0f) - ((now & (int)Button.LB) != 0 ? 1f : 0f);
                jump |= Combo(jumpCombo.Value, now);
                stop |= Combo(stopCombo.Value, now);
                race |= Combo(raceCombo.Value, now);
                marker |= Combo(markerCombo.Value, now);
                forward |= Combo(forwardCombo.Value, now);
                back |= Combo(backCombo.Value, now);
            }
            BlockDpad(inMenu || bumperHeld || noClip);
            BoostInput(boost && !noClip);

            if (keyJump.Value && jump && !jumpWasHeld && !noClip) Jump();
            if (keyStop.Value && stop && !stopWasHeld && !noClip) QuickStop();
            jumpWasHeld = jump;
            stopWasHeld = stop;
            if (inMenu) return;

            if (toggle && !noClipWasHeld && (noClip || keyNoClip.Value))
            {
                if (noClip) StopNoClip();
                else StartNoClip();
            }
            noClipWasHeld = toggle;
            if (noClip)
            {
                if (Repeat(4, faster)) flySpeed = Mathf.Min(flySpeed * 1.25f, 200f);
                if (Repeat(5, slower)) flySpeed = Mathf.Max(flySpeed / 1.25f, 2f);
                Fly();
                return;
            }

            if (Repeat(0, keyCheckpoint.Value && (race || Down(0x75)))) Teleport();
            if (Repeat(1, keyMarker.Value && (marker || Down(0x77)))) TeleportToMarker();
            if (Repeat(2, keyNudge.Value && forward)) Nudge(1f);
            if (Repeat(3, keyNudge.Value && back)) Nudge(-1f);
        }

        public override void OnGUI()
        {
            DrawPlayerOverlay();
            DrawMenu();
            DrawChaos();
            if (!noClip || !showControls.Value) return;
            DrawNoClipHelp();
        }

        public override void OnUpdate()
        {
            RainbowName.Update();
            try { TuningUpdate(); }
            catch (Exception e) { LoggerInstance.Warning($"Tuning failed: {e}"); }
            ApplyFov(Camera.main);
            try { TrackPlayers(); }
            catch (Exception e) { LoggerInstance.Warning($"Player tracking failed: {e}"); }
            bool inMenu = MenuUpdate();
            if (watched == null) PollControllers(inMenu); 
            if (inMenu) return;
            if (Pressed(0x79)) DumpMarkers();
            if (Pressed(0x78)) Dump();
        }

        static Transform NextCheckpoint()
        {
            var checkpoints = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()
            .Where(m => m.GetType().Name == "Race2Checkpoint")
            .Select(m => m.transform)
            .ToArray();

            bool Marked(Transform c, string name)
            {
                var child = c.Find(name);
                return child != null && child.gameObject.activeSelf;
            }

            return checkpoints.FirstOrDefault(c => Marked(c, "IfNext"))
            ?? checkpoints.FirstOrDefault(c => Marked(c, "IfFinish"));
        }

        static Transform FindSled()
        {
            var cam = Camera.main;
            return UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()
            .Where(m => m.GetType().Name == "SnowmobileController")
            .Select(m => m.transform)
            .OrderBy(t => cam ? Vector3.Distance(cam.transform.position, t.position) : 0f)
            .FirstOrDefault();
        }

        const System.Reflection.BindingFlags Fields = System.Reflection.BindingFlags.Instance |
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

        static object Get(object o, string field) => o?.GetType().GetField(field, Fields)?.GetValue(o);

        void TeleportToMarker()
        {
            var manager = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()
            .FirstOrDefault(m => m.GetType().Name == "RouteManager");
            var points = Get(Get(Get(manager, "Route"), "LODCEKPHINP"), "EEALFJEDGID") as System.Collections.IList;
            if (points == null || points.Count == 0)
            {
                LoggerInstance.Warning("Route not found or empty");
                return;
            }

            int next = points.Count > 1 ? 1 : 0;
            if (!(Get(points[next], "KMFHFHOFBFH") is Vector2 p))
            {
                LoggerInstance.Warning("Route point has no position");
                return;
            }

            if (!Physics.Raycast(new Vector3(p.x, 5000f, p.y), Vector3.down, out var hit, 10000f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                LoggerInstance.Warning($"No ground found at route point {p}");
                return;
            }
            var sled = FindSled();
            if (sled != null) LoggerInstance.Msg($"Sled was at {sled.position}, going to route point at {p}");
            if (sled == null) { LoggerInstance.Warning("Sled not found"); return; }
            MoveSled(hit.point);

            var old = (Array)points;
            var shorter = Array.CreateInstance(old.GetType().GetElementType(), old.Length <= 2 ? 0 : old.Length - 1);
            for (int i = 0, j = 0; j < shorter.Length; i++)
                if (i != next) shorter.SetValue(old.GetValue(i), j++);

                var route = Get(manager, "Route");
            var data = Get(route, "LODCEKPHINP");
            data.GetType().GetField("EEALFJEDGID", Fields).SetValue(data, shorter);

            var setter = route.GetType().GetMethod("ALDECJNAILK", Fields);
            if (setter == null) LoggerInstance.Warning("Route setter not found");
            else setter.Invoke(route, new[] { data });
            LoggerInstance.Msg($"Route points left: {shorter.Length}");
        }

        void Teleport()
        {
            var target = NextCheckpoint();
            if (target == null) { LoggerInstance.Warning("Next checkpoint not found"); return; }
            MoveSled(target.position);
        }

        void Nudge(float direction)
        {
            var sled = FindSled();
            if (sled == null) { LoggerInstance.Warning("Sled not found"); return; }
            MoveSled(sled.position + sled.forward * (0.3048f * direction), 0f, false);
        }

        void MoveSled(Vector3 destination, float lift = 2f, bool stop = true)
        {
            var sled = FindSled();
            if (sled == null) { LoggerInstance.Warning("Sled not found"); return; }

            Vector3 offset = destination + Vector3.up * lift - sled.position;
            var root = sled.root;
            var bodies = root.GetComponentsInChildren<Rigidbody>();
            var positions = bodies.Select(b => b.position + offset).ToArray();

            root.position += offset;
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i].position = positions[i];
                bodies[i].transform.position = positions[i];
                if (stop && !bodies[i].isKinematic)
                {
                    bodies[i].velocity = Vector3.zero;
                    bodies[i].angularVelocity = Vector3.zero;
                }
            }
            Physics.SyncTransforms();
            LoggerInstance.Msg($"Teleported to {destination}");
        }

        void DumpMarkers()
        {
            var manager = UnityEngine.Object.FindObjectsOfType<MonoBehaviour>()
            .FirstOrDefault(m => m.GetType().Name == "RouteManager");
            var route = Get(manager, "Route");
            var inner = Get(route, "LODCEKPHINP");
            foreach (var target in new object[] { manager, route, inner })
            {
                if (target == null) continue;
                foreach (var method in target.GetType().GetMethods(Fields | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    try
                    {
                        var args = string.Join(", ", method.GetParameters().Select(x => x.ParameterType.Name + " " + x.Name));
                        LoggerInstance.Msg($"METHOD {target.GetType().Name}: {method.ReturnType.Name} {method.Name}({args})");
                    }
                    catch (Exception e) { LoggerInstance.Msg($"METHOD {method.Name}: {e.Message}"); }
                }
            }
            LoggerInstance.Msg("METHOD list done");
        }

        void Dump()
        {
            var all = Resources.FindObjectsOfTypeAll<Transform>()
            .Where(t => t.gameObject.scene.isLoaded && Keywords.Any(k => t.name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0));
            foreach (var t in all)
            {
                string path = t.name;
                for (var p = t.parent; p != null; p = p.parent) path = $"{p.name}[{p.GetSiblingIndex()}]/{path}";
                var scripts = string.Join(",", t.GetComponents<MonoBehaviour>().Where(c => c != null).Select(c => c.GetType().Name));
                LoggerInstance.Msg($"{path} #{t.GetSiblingIndex()} active={t.gameObject.activeInHierarchy} scripts={scripts} pos={t.position}");
            }
        }
    }
}
