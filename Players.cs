using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace WaypointTeleport
{
    public partial class Mod
    {
        const int MaxListed = 15;
        List<Item> mainItems;
        float mainScroll;
        int mainSelected;
        Action pageBack;

        class Remote
        {
            public Transform Body;
            public string Name;
            public Vector3 Last;
            public float Speed, SampledAt, LostAt;
            public bool UsesMenu;
        }
        readonly List<Remote> remotes = new List<Remote>();
        float findRemotesAt;
        Remote followed, watched;
        Transform mySled;
        MelonPreferences_Entry<bool> nameTags;
        MelonPreferences_Entry<string> favorites;

        static Transform spectated;
        static Vector3 spectatePosition;
        readonly List<InputAction> spectateFrozen = new List<InputAction>();

        void InitPlayers(MelonPreferences_Category category)
        {
            nameTags = category.CreateEntry("NameTags", false);
            favorites = category.CreateEntry("Favorites", "");
            RenderPipelineManager.beginCameraRendering += (context, camera) => PlaceSpectateCamera();
            Camera.onPreCull += camera => PlaceSpectateCamera();
        }

        static string PlayerName(Transform sled)
        {
            foreach (var part in sled.root.GetComponentsInChildren<Component>(true))
            {
                if (part == null || !part.GetType().Name.Contains("TextMesh")) continue;
                var text = part.GetType().GetProperty("text")?.GetValue(part, null) as string;
                if (text == null) continue;
                text = Plain(Regex.Replace(text, "<[^>]*>", "")).Trim();
                if (LooksLikeName(text)) return text;
            }
            return null;
        }

        static bool HasMarker(Transform sled) =>
        sled.root.GetComponentsInChildren<Component>(true).Any(part =>
        part != null && part.GetType().Name.Contains("TextMesh") &&
        RainbowName.HasTag(part.GetType().GetProperty("text")?.GetValue(part, null) as string));


        static string Plain(string text)
        {
            try { return text.Normalize(NormalizationForm.FormKC); }
            catch (ArgumentException) { return text; }
        }


        static readonly Regex DashboardText = new Regex(@"^[\d\s.,:x/-]*(rpm|km/?h|kph|mph)[\d\s.,:x/-]*$", RegexOptions.IgnoreCase);

        static bool LooksLikeName(string text) =>
        !DashboardText.IsMatch(text) && text.Any(c => char.IsLetter(c) || char.IsSurrogate(c)
        || (c != '\u00B0' && char.GetUnicodeCategory(c) == UnicodeCategory.OtherSymbol));

        static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

        static Vector3 Flat(Vector3 direction)
        {
            direction.y = 0f;
            return direction.sqrMagnitude < 0.01f ? Vector3.forward : direction.normalized;
        }

        void FindRemotes()
        {
            var bodies = Object.FindObjectsOfType<Transform>()
            .Where(t => t.parent == null && t.name.StartsWith("SnowmobileRemote"))
            .Select(t => t.GetComponentInChildren<Rigidbody>()?.transform ?? t)
            .ToList();
            foreach (var r in remotes)
            {
                if (r.Body != null && bodies.Contains(r.Body)) r.LostAt = 0f;
                else if (r.LostAt == 0f) r.LostAt = Time.unscaledTime;
            }
            foreach (var body in bodies)
            {
                var remote = remotes.FirstOrDefault(r => r.Body == body);
                var name = PlayerName(body);
                if (remote == null)
                {
                    remote = remotes.FirstOrDefault(r => r.LostAt > 0f && r.Name == name);
                    if (remote == null)
                    {

                        if (name == null && remotes.Any(r => r.LostAt > 0f)) continue;
                        remotes.Add(remote = new Remote());
                    }
                    remote.Body = body;
                    remote.Last = body.position;
                    remote.SampledAt = Time.unscaledTime;
                    remote.LostAt = 0f;
                }
                remote.Name = name ?? remote.Name ?? $"Player {remotes.IndexOf(remote) + 1}";
                remote.UsesMenu = HasMarker(body);
            }
            remotes.RemoveAll(r => r.LostAt > 0f && Time.unscaledTime - r.LostAt > 15f);
        }

        void TrackPlayers()
        {

            bool needed = menuOpen || nameTags.Value || followed != null || watched != null;
            if (!needed) return;
            if (remotes.Any(r => r.Body == null)) findRemotesAt = Mathf.Min(findRemotesAt, Time.unscaledTime + 0.5f);
            if (Time.unscaledTime >= findRemotesAt)
            {
                findRemotesAt = Time.unscaledTime + 2f;
                FindRemotes();
                mySled = FindSled();
            }
            foreach (var r in remotes)
            {
                float passed = Time.unscaledTime - r.SampledAt;
                if (r.Body == null || passed < 0.25f) continue;
                r.Speed = Vector3.Distance(r.Last, r.Body.position) / passed;
                r.Last = r.Body.position;
                r.SampledAt = Time.unscaledTime;
            }
            if (followed != null && !remotes.Contains(followed)) followed = null;
            if (watched != null)
            {
                if (!remotes.Contains(watched)) StopSpectating();
                else spectated = watched.Body;
            }
        }

        bool IsFavorite(string name) => favorites.Value.Split('\n').Contains(name);

        void ToggleFavorite(string name)
        {
            var names = favorites.Value.Split('\n').Where(n => n.Length > 0).ToList();
            if (!names.Remove(name)) names.Add(name);
            favorites.Value = string.Join("\n", names);
        }


        string Bearing(Transform target)
        {
            var camera = Camera.main;
            if (target == null || camera == null) return "...";
            var from = mySled != null ? mySled.position : camera.transform.position;
            float angle = Vector3.SignedAngle(Flat(camera.transform.forward), Flat(target.position - from), Vector3.up);
            const string arrows = "\u2191\u2197\u2192\u2198\u2193\u2199\u2190\u2196";
            int index = (Mathf.RoundToInt(angle / 45f) + 8) % 8;
            return $"{arrows[index]} {Vector3.Distance(from, target.position):0} m";
        }

        void ShowPlayers()
        {
            FindRemotes();
            var mine = mySled = FindSled();
            var from = mine != null ? mine.position : Vector3.zero;
            var list = new List<Item>
            {
                new Item { Header = "Online Players", Name = "Name Tags", On = () => nameTags.Value,
                    Select = () => nameTags.Value = !nameTags.Value, Adjust = d => nameTags.Value = d < 0 }
            };
            foreach (var remote in remotes.Where(r => r.Body != null).OrderByDescending(r => IsFavorite(r.Name))
                .ThenBy(r => Vector3.Distance(from, r.Body.position)).Take(MaxListed))
            {
                var player = remote;
                string text = "";
                float next = 0f;
                list.Add(new Item
                {
                    Name = (IsFavorite(player.Name) ? "\u2605 " : "") + (player.UsesMenu ? "[TNCL] " : "") + player.Name,
                         Live = () =>
                         {
                             if (Time.unscaledTime >= next) { next = Time.unscaledTime + 0.25f; text = Bearing(player.Body); }
                             return text;
                         },
                         Select = () => ShowPlayer(player)
                });
            }
            if (list.Count == 1) list.Add(new Item { Name = "No players found", Button = "Back", Select = ShowMain });
            ShowPage(list);
        }

        void ShowPlayer(Remote player)
        {
            Action IfHere(Action action) => () =>
            {
                if (player.Body == null) ShowPlayers();
                else action();
            };

                void ToList()
                {
                    ShowPlayers();
                    selected = Mathf.Max(0, items.FindIndex(i => i.Name.EndsWith(player.Name)));
                }
                ShowPage(new List<Item>
                {
                    new Item { Header = player.Name, Name = "Teleport Beside", Select = IfHere(() =>
                        {
                            StopSpectating();
                            MoveSled(player.Body.position + player.Body.right * 3f);
                        }) },
                        new Item { Name = "Teleport Behind", Select = IfHere(() =>
                            {
                                StopSpectating();
                                TeleportBehind(player.Body);
                            }) },
                            new Item { Name = "Spectate", Button = "Watch", Select = IfHere(() => StartSpectating(player)) },
                         new Item { Name = "Follow Marker", On = () => followed == player,
                             Select = () => followed = followed == player ? null : player,
                         Adjust = d => followed = d < 0 ? player : null },
                         new Item { Name = "Favorite", On = () => IsFavorite(player.Name),
                             Select = () => ToggleFavorite(player.Name),
                         Adjust = d => { if (IsFavorite(player.Name) != d < 0) ToggleFavorite(player.Name); } },
                         new Item { Name = "Speed", Info = true, Live = () => player.Body == null ? "..." : $"{player.Speed * 3.6f:0} km/h" },
                         new Item { Name = "Height", Info = true, Live = () =>
                             {
                                 if (player.Body == null || mySled == null) return "--";
                                 float difference = player.Body.position.y - mySled.position.y;
                                 return $"{Mathf.Abs(difference):0} m {(difference >= 0f ? "above" : "below")}";
                             } }
                });
                pageBack = ToList;
        }

        void TeleportBehind(Transform target)
        {
            var facing = Flat(target.forward);
            MoveSled(target.position - facing * 4f);
            var sled = FindSled();
            if (sled == null) return;
            var turnBy = Quaternion.AngleAxis(Vector3.SignedAngle(Flat(sled.forward), facing, Vector3.up), Vector3.up);
            var pivot = sled.position;
            var bodies = sled.root.GetComponentsInChildren<Rigidbody>();
            var positions = bodies.Select(b => pivot + turnBy * (b.position - pivot)).ToArray();
            var rotations = bodies.Select(b => turnBy * b.rotation).ToArray();
            sled.root.RotateAround(pivot, Vector3.up, turnBy.eulerAngles.y);
            for (int i = 0; i < bodies.Length; i++)
            {
                bodies[i].position = bodies[i].transform.position = positions[i];
                bodies[i].rotation = bodies[i].transform.rotation = rotations[i];
            }
            Physics.SyncTransforms();
        }

        void StartSpectating(Remote player)
        {
            var target = player.Body;
            watched = player;
            if (noClip) StopNoClip();
            spectated = target;
            spectatePosition = target.position - Flat(target.forward) * 7f + Vector3.up * 3f;
            boostWasDown = false;
            foreach (var action in InputSystem.ListEnabledActions())
            {
                action.Disable();
                spectateFrozen.Add(action);
            }
        }

        void StopSpectating()
        {
            watched = null;
            spectated = null;
            foreach (var action in spectateFrozen) action.Enable();
            spectateFrozen.Clear();
        }

        void MoveSpectateCamera()
        {
            if (spectated == null) return;
            var wanted = spectated.position - Flat(spectated.forward) * 7f + Vector3.up * 3f;
            spectatePosition = Vector3.Distance(spectatePosition, wanted) > 30f
            ? wanted : Vector3.Lerp(spectatePosition, wanted, 8f * Time.unscaledDeltaTime);
            PlaceSpectateCamera();
        }

        static void PlaceSpectateCamera()
        {
            var camera = Camera.main;
            if (spectated == null || camera == null) return;
            camera.transform.position = spectatePosition;
            camera.transform.LookAt(spectated.position + Vector3.up);
        }

        void DrawPlayerOverlay()
        {
            var camera = Camera.main;
            if (camera == null) return;
            float s = Screen.height / 1080f;

            void Label(float x, float y, string text, Color color)
            {

                var style = new GUIStyle(GUI.skin.label) { font = menuFont, fontSize = Mathf.RoundToInt(16f * s), fontStyle = FontStyle.Bold, wordWrap = false };
                float width = style.CalcSize(new GUIContent(text)).x + 36f * s;
                var box = new Rect(x - width / 2f, y - 15f * s, width, 30f * s);
                Fill(box, new Color(0f, 0f, 0f, 0.6f));
                Write(box, text, menuFont, 16f * s, color, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            foreach (var player in remotes)
            {
                if (player.Body == null || (player != followed && !nameTags.Value)) continue;
                var point = camera.WorldToScreenPoint(player.Body.position + Vector3.up * 2.5f);
                bool visible = point.z > 0f && point.x >= 0f && point.x <= Screen.width && point.y >= 0f && point.y <= Screen.height;
                string text = $"{(player.UsesMenu ? "[TNCL] " : "")}{player.Name}  {Vector3.Distance(camera.transform.position, player.Body.position):0} m";
                if (visible)
                    Label(point.x, Screen.height - point.y, text, player == followed ? Yellow : Teal);
                else if (player == followed)
                {

                    var local = camera.transform.InverseTransformPoint(player.Body.position);
                    var way = new Vector2(local.x, local.y);
                    if (way.sqrMagnitude < 0.01f) way = Vector2.down;
                    way = way.normalized * (Screen.height * 0.4f);
                    string arrow = Mathf.Abs(way.x) > Mathf.Abs(way.y) ? (way.x > 0f ? "\u2192" : "\u2190") : (way.y > 0f ? "\u2191" : "\u2193");
                    Label(Screen.width / 2f + way.x, Screen.height / 2f - way.y, $"{arrow} {text}", Yellow);
                }
            }

            if (spectated != null)
                Label(Screen.width / 2f, Screen.height - 50f * s, "SPECTATING    B / \u25CB to stop", Soft);
        }

        void ShowPage(List<Item> page)
        {
            if (mainItems == null) { mainItems = items; mainSelected = selected; mainScroll = scroll; scroll = 0f; }
            items = page;
            pageBack = null;
            selected = 0;
        }

        void GoBack()
        {
            if (pageBack != null) pageBack();
            else ShowMain();
        }

        void ShowMain()
        {
            if (mainItems == null) return;
            items = mainItems;
            mainItems = null;
            pageBack = null;
            selected = mainSelected;
            scroll = mainScroll;
        }
    }
}
