using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;

namespace WaypointTeleport
{
    public partial class Mod
    {
        bool menuOpen, menuClosing, cursorWasVisible;
        CursorLockMode cursorWasLocked;
        int selected, lastButtons;
        float scroll;
        Font menuFont;
        MelonPreferences_Entry<string> menuCombo;

        class Item
        {
            public string Name, Header;
            public string Button = "Teleport";
            public Func<bool> On;
            public Func<string> Value;
            public Func<float> Fill;
            public Func<string> Live;
            public bool Info;
            public Action Select;
            public Action<int> Adjust;
        }
        List<Item> items;
        Font titleFont, headerFont;
        Texture2D circle;

        void InitMenu(MelonPreferences_Category category)
        {
            menuCombo = category.CreateEntry("MenuButtons", "RB+DpadLeft");
            Item Toggle(string name, Func<bool> get, Action flip) => new Item
            {
                Name = name, On = get, Select = flip,
                Adjust = d => { if (get() != d < 0) flip(); }
            };
            var noClipRow = Toggle("No Clip", () => noClip, () =>
            {
                StopSpectating();
                if (noClip) StopNoClip(); else StartNoClip();
            });
                noClipRow.Header = "No Clip";
                var nameRow = Toggle("Colored Name", () => RainbowName.Enabled, () => RainbowName.Enabled = !RainbowName.Enabled);
                nameRow.Header = "Name (applies on next join)";

                InitExtras(category);
                InitPlayers(category);
                InitTuning(category);
                InitSledSound(category);
                InitSavedSettings(category);
                Item Hotkey(string name, MelonPreferences_Entry<bool> entry) =>
                Toggle(name, () => entry.Value, () => entry.Value = !entry.Value);
                var firstKey = Hotkey($"Checkpoint ({KeyName(raceCombo.Value)})", keyCheckpoint);
                firstKey.Header = "Hotkeys";
                Item ColorRow(string name, MelonPreferences_Entry<int> channel) => new Item
                {
                    Name = name, Value = () => $"{channel.Value}", Fill = () => channel.Value / 255f,
                    Adjust = d =>
                    {
                        channel.Value = Mathf.Clamp(channel.Value + d * 15, 0, 255);
                        lightOn.Value = true;
                        rainbowLight = false;
                    }
                };

                items = new List<Item>
                {
                    new Item { Header = "Teleport", Name = "Next Checkpoint", Select = Teleport },
                    new Item { Name = "Map Marker", Select = TeleportToMarker },
                    new Item { Name = "Nudge Forward", Select = () => Nudge(1f) },
                    new Item { Name = "Nudge Backward", Select = () => Nudge(-1f) },
                    new Item { Header = "Sled", Name = "Boost (L3)", On = () => boostOn.Value,
                        Select = () => boostOn.Value = !boostOn.Value, Adjust = d => boostOn.Value = d < 0 },
                        new Item { Name = "Boost Power", Value = () => BoostNames[Level],
                            Adjust = d => boostLevel.Value = Mathf.Clamp(Level + d, 0, BoostPower.Length - 1) },
                            new Item { Name = "Seatbelt", On = () => seatbeltOn.Value,
                                Select = () => seatbeltOn.Value = !seatbeltOn.Value, Adjust = d => seatbeltOn.Value = d < 0 },
                                new Item { Name = $"Jump ({KeyName(jumpCombo.Value)})", Button = "Jump", Select = Jump },
                                new Item { Name = "Jump Power", Value = () => JumpNames[JumpStrength],
                                    Adjust = d => jumpLevel.Value = Mathf.Clamp(JumpStrength + d, 0, JumpPower.Length - 1) },
                                    new Item { Name = $"Quick Stop ({KeyName(stopCombo.Value)})", Button = "Stop", Select = QuickStop },
                                    new Item { Name = "Headlight Color", On = () => lightOn.Value,
                                        Select = () => lightOn.Value = !lightOn.Value, Adjust = d => lightOn.Value = d < 0 },
                                        Toggle("Rainbow Light", () => rainbowLight, () =>
                                        {
                                            rainbowLight = !rainbowLight;
                                            if (rainbowLight) lightOn.Value = true;
                                        }),
                                        ColorRow("Red", lightRed),
                                        ColorRow("Green", lightGreen),
                                        ColorRow("Blue", lightBlue),
                                        new Item { Header = "World and View", Name = "Gravity", Value = () => GravityNames[gravity],
                                            Adjust = d => SetGravity(gravity + d) },
                                            new Item { Name = "FOV", Value = () => fovOffset.Value == 0 ? "Normal" : $"{fovOffset.Value:+0;-0}",
                                            Adjust = d => fovOffset.Value = Mathf.Clamp(fovOffset.Value + d * 5, -20, 50) },
                                            noClipRow,
                                            new Item { Name = "Fly Speed", Value = () => $"{flySpeed:0} m/s", Fill = () => Mathf.InverseLerp(2f, 200f, flySpeed),
                                            Adjust = d => flySpeed = Mathf.Clamp(d > 0 ? flySpeed * 1.25f : flySpeed / 1.25f, 2f, 200f) },
                                            Toggle("Show Controls", () => showControls.Value, () => showControls.Value = !showControls.Value),
                                            firstKey,
                                            Hotkey($"Marker ({KeyName(markerCombo.Value)})", keyMarker),
                                            Hotkey($"Nudge ({KeyName(forwardCombo.Value)}/Down)", keyNudge),
                                            Hotkey($"No Clip ({KeyName(noClipCombo.Value)})", keyNoClip),
                                            Hotkey($"Jump ({KeyName(jumpCombo.Value)})", keyJump),
                                            Hotkey($"Quick Stop ({KeyName(stopCombo.Value)})", keyStop),
                                            nameRow,
                                            new Item { Name = "Name Colors", Value = () => RainbowName.PresetName, Adjust = RainbowName.CyclePreset },
                                            new Item { Header = "Achievements", Name = "Unlock All", Button = "Unlock", Live = UnlockLabel, Select = UnlockAchievements }
                };



                items.InsertRange(items.FindIndex(i => i.Header == "World and View"), TuningRows());
                items.InsertRange(items.FindIndex(i => i.Name == "Reset Tuning"), SledFunRows());
                items.Insert(items.FindIndex(i => i.Name == "Reset Tuning"), SledSoundRow());
                items.InsertRange(items.FindIndex(i => i.Name == "FOV") + 1, WorldRows());
                items.InsertRange(items.FindIndex(i => i.Header == "Achievements"), new[]
                {
                    new Item { Header = "Tricks", Name = "Backflip", Button = "Go", Select = Backflip },
                    new Item { Name = "Frontflip", Button = "Go", Select = Frontflip },
                    new Item { Name = "Barrel Roll", Button = "Go", Select = BarrelRoll },
                    new Item { Name = "360 Spin", Button = "Go", Select = Spin360 },
                    new Item { Name = "Nod Yes", Button = "Go", Select = NodYes },
                    new Item { Name = "Shake No", Button = "Go", Select = ShakeNo },
                    new Item { Name = "Take a Bow", Button = "Go", Select = Bow },
                    new Item { Name = "Happy Hops", Button = "Go", Select = HappyHops },
                    new Item { Name = "Shimmy", Button = "Go", Select = Shimmy },
                    new Item { Name = "Side Rock", Button = "Go", Select = SideRock },
                    new Item { Name = "Dance Party", Button = "Go", Select = DanceParty },
                    new Item { Name = "Double Backflip", Button = "Go", Select = DoubleBackflip },
                    new Item { Name = "Corkscrew", Button = "Go", Select = Corkscrew },
                    new Item { Name = "Helicopter", Button = "Go", Select = Helicopter },
                    new Item { Name = "Victory Pose", Button = "Go", Select = VictoryPose },
                    new Item { Name = "Tail Spin", Button = "Go", Select = TailSpin },
                    new Item { Name = "Moonwalk", Button = "Go", Select = Moonwalk },
                    new Item { Name = "Grand Finale", Button = "Go", Select = GrandFinale }
                });

                var pages = new List<List<Item>>();
                foreach (var item in items)
                {
                    if (item.Header != null) pages.Add(new List<Item>());
                    pages[pages.Count - 1].Add(item);
                }
                items = pages.Select(page => new Item
                {
                    Name = page[0].Header.Split('(')[0].Trim(), Button = "Open", Select = () => ShowPage(page)
                }).ToList();
                items.Insert(1, new Item { Name = "Online Players", Button = "Open", Select = ShowPlayers });
        }


        static Font FindFont(Font[] fonts, params string[] names) =>
        names.SelectMany(n => fonts.Where(f => f.name.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)).FirstOrDefault();

        void OpenMenu()
        {
            ShowMain();
            menuOpen = true;
            selected = 0;
            Pressed(0x0D); Pressed(0x1B);
            BlockDpad(true);
            BlockBack(true);
            cursorWasVisible = Cursor.visible;
            cursorWasLocked = Cursor.lockState;
            LoadFonts();
        }


        void LoadFonts()
        {
            if (menuFont == null)
            {
                var fonts = Resources.FindObjectsOfTypeAll<Font>();
                LoggerInstance.Msg("Fonts loaded: " + string.Join(", ", fonts.Select(f => f.name)));
                menuFont = FindFont(fonts, "Jura", "Jamjuree", "Exo") ?? FindFont(fonts, "Regular");
                headerFont = FindFont(fonts, "ExtraCondensed", "Condensed") ?? menuFont;
                titleFont = FindFont(fonts, "Nasalization", "Orbitron", "Title") ?? headerFont;
            }
        }

        void DrawNoClipHelp()
        {
            LoadFonts();
            float s = Screen.height / 1080f, width = 640f * s, height = 188f * s;
            float x = (Screen.width - width) / 2f, y = Screen.height - height - 24f * s;
            float left = x + 23f * s, inner = width - 46f * s;
            Fill(new Rect(x, y, width, height), new Color(0.06f, 0.055f, 0.045f, 0.92f));
            Write(new Rect(left, y + 10f * s, inner, 34f * s), "NO CLIP", titleFont, 30f * s, Teal, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Write(new Rect(left, y + 10f * s, inner, 34f * s), $"{flySpeed:0} m/s", headerFont, 24f * s, Yellow, TextAnchor.MiddleRight, FontStyle.Bold);
            Fill(new Rect(left, y + 50f * s, inner, Mathf.Max(1f, s)), Dim);
            Fill(new Rect(left, y + 50f * s, 48f * s, 3f * s), Yellow);

            var rows = new[]
            {
                ("Move", "Left stick"), ("Faster", KeyName(fasterCombo.Value)),
                ("Up / Down", "R2 / L2"), ("Slower", KeyName(slowerCombo.Value)),
                ("Turn", "L1 / R1"), ("Exit", KeyName(noClipCombo.Value))
            };
            for (int i = 0; i < rows.Length; i++)
            {
                var cell = new Rect(left + (i % 2) * (inner / 2f + 8f * s), y + (62f + i / 2 * 39f) * s, inner / 2f - 8f * s, 34f * s);
                Write(cell, rows[i].Item1, menuFont, 17f * s, Soft);
                var box = new Rect(cell.xMax - 150f * s, cell.y, 150f * s, cell.height);
                Outline(box, Dim, 2f * s);
                Write(box, rows[i].Item2, menuFont, 16f * s, Color.white, TextAnchor.MiddleCenter);
            }
        }

        void CloseMenu(bool now)
        {
            StopSpectating();
            menuOpen = false;
            menuClosing = !now;
            Cursor.visible = cursorWasVisible;
            Cursor.lockState = cursorWasLocked;
            StoreSettings();
            MelonPreferences.Save();
            if (now) ReleaseInput();
        }

        void ReleaseInput()
        {
            BlockDpad(false);
            BlockBack(false);
            menuClosing = false;
        }


        bool MenuUpdate()
        {
            int now = 0;
            for (uint i = 0; i < 4; i++)
            {
                if (XInputGetState(i, out var state) != 0 || !Application.isFocused) continue;
                now |= state.Buttons;
            }
            bool toggle = Pressed(0x74) || (Combo(menuCombo.Value, now) && !Combo(menuCombo.Value, lastButtons));
            int tapped = now & ~lastButtons;
            lastButtons = now;

            if (menuClosing)
            {
                if ((now & (0x000F | (int)Button.B)) == 0) ReleaseInput();
                return true;
            }
            if (!menuOpen)
            {
                if (toggle) { OpenMenu(); PlaySound(SelectSound); }
                return menuOpen;
            }

            if (!toggle && watched != null && ((tapped & (int)Button.B) != 0 || Pressed(0x1B))) { PlaySound(BackSound); StopSpectating(); return true; }
            if (!toggle && mainItems != null && ((tapped & (int)Button.B) != 0 || Pressed(0x1B))) { PlaySound(BackSound); GoBack(); return true; }
            if (toggle || (tapped & (int)Button.B) != 0 || Pressed(0x1B)) { PlaySound(BackSound); CloseMenu(false); return true; }

            bool up = (now & (int)Button.DpadUp) != 0 || Down(0x26);
            bool down = (now & (int)Button.DpadDown) != 0 || Down(0x28);
            bool left = (now & (int)Button.DpadLeft) != 0 || Down(0x25);
            bool right = (now & (int)Button.DpadRight) != 0 || Down(0x27);
            if (Repeat(6, up)) { selected = (selected + items.Count - 1) % items.Count; PlaySound(MoveSound); }
            if (Repeat(7, down)) { selected = (selected + 1) % items.Count; PlaySound(MoveSound); }
            var item = items[selected];
            if (Repeat(8, left) && item.Adjust != null) { item.Adjust(-1); PlaySound(MoveSound); }
            if (Repeat(9, right) && item.Adjust != null) { item.Adjust(1); PlaySound(MoveSound); }
            bool pick = (tapped & (int)Button.A) != 0 && (now & (int)Button.RB) == 0;
            if ((pick || Pressed(0x0D)) && item.Select != null) { PlaySound(SelectSound); item.Select(); }
            return true;
        }

        static void Fill(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        static readonly Color Yellow = new Color(0.93f, 1f, 0f), Teal = new Color(0.1f, 0.87f, 0.76f),
        Dim = new Color(1f, 1f, 1f, 0.3f), Soft = new Color(1f, 1f, 1f, 0.85f);

        static void Outline(Rect r, Color color, float t)
        {
            Fill(new Rect(r.x, r.y, r.width, t), color);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), color);
            Fill(new Rect(r.x, r.y, t, r.height), color);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), color);
        }

        static void Write(Rect r, string text, Font font, float size, Color color,
                          TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle weight = FontStyle.Normal)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                font = font, fontSize = Mathf.RoundToInt(size), alignment = anchor, fontStyle = weight,
                wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset()
            };
            style.normal.textColor = style.hover.textColor = color;
            GUI.Label(r, text, style);
        }

        bool Click(Rect r)
        {
            if (!GUI.Button(r, GUIContent.none, GUIStyle.none)) return false;
            PlaySound(SelectSound);
            return true;
        }

        void Prompt(Rect r, string key, string label, float s)
        {
            if (circle == null)
            {
                circle = new Texture2D(64, 64) { hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < 64; x++)
                    for (int y = 0; y < 64; y++)
                        circle.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(32f - Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)))));
                circle.Apply();
            }
            Fill(r, new Color(0f, 0f, 0f, 0.7f));
            var dot = new Rect(r.x + 5f * s, r.y + 3f * s, 25f * s, 25f * s);
            var old = GUI.color;
            GUI.color = Yellow;
            GUI.DrawTexture(dot, circle);
            GUI.color = old;
            Write(dot, key, menuFont, 17f * s, Color.black, TextAnchor.MiddleCenter, FontStyle.Bold);
            Write(new Rect(dot.xMax + 9f * s, r.y, r.width, r.height), label, menuFont, 16f * s, Color.white);
        }

        void DrawMenu()
        {
            if (!menuOpen) return;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;

            float s = Screen.height / 1080f, left = 23f * s, right = 503f * s, y = 118f * s;
            float listHeight = 0f;
            for (int i = 0; i < items.Count; i++)
                listHeight += (items[i].Header == null ? 45f : i > 0 ? 113f : 89f) * s;
            listHeight = Mathf.Min(listHeight, 360f * s);
            float height = y + listHeight + 100f * s;
            Fill(new Rect(0f, 0f, 540f * s, height), new Color(0.06f, 0.055f, 0.045f, 0.92f));
            Write(new Rect(left, 18f * s, right, 40f * s), "TNCL", titleFont, 44f * s, Teal, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            Write(new Rect(left, 58f * s, right, 22f * s), "MOD MENU", titleFont, 20f * s, Dim, TextAnchor.MiddleLeft, FontStyle.BoldAndItalic);
            float listTop = y, listBottom = y + listHeight + 1f;
            if (Event.current.type == EventType.ScrollWheel)
                selected = Mathf.Clamp(selected + (Event.current.delta.y > 0f ? 1 : -1), 0, items.Count - 1);
            float top = 0f, bottom = 0f;
            for (int i = 0; i <= selected; i++)
            {
                top = bottom;
                if (items[i].Header != null) bottom += (i > 0 ? 68f : 44f) * s;
                bottom += 45f * s;
            }
            scroll = Mathf.Max(0f, Mathf.Clamp(scroll, bottom - (listBottom - listTop), top));
            y -= scroll;

            var shown = items;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.Header != null)
                {
                    if (i > 0)
                    {
                        if (y + 10f * s >= listTop && y + 10f * s < listBottom)
                            Fill(new Rect(left, y + 10f * s, right - left, Mathf.Max(1f, s)), Dim);
                        y += 24f * s;
                    }
                    if (y >= listTop - 1f && y + 34f * s <= listBottom)
                        Write(new Rect(left, y, right, 34f * s), item.Header, headerFont, 22f * s, Yellow, TextAnchor.MiddleLeft, FontStyle.Bold);
                    y += 44f * s;
                }

                var row = new Rect(left, y, right - left, 40f * s);
                y += 45f * s;
                if (row.y < listTop - 1f || row.yMax > listBottom) continue;
                if (Event.current.type == EventType.MouseMove && row.Contains(Event.current.mousePosition)) selected = i;
                bool active = i == selected;
                if (active)
                {
                    Fill(new Rect(row.x - 6f * s, row.y, row.width + (item.Button == "Open" ? 20f : 6f) * s, row.height), new Color(1f, 1f, 1f, 0.09f));
                    Fill(new Rect(row.x - 10f * s, row.y, 4f * s, row.height), Yellow);
                }
                Write(new Rect(row.x + 3f * s, row.y, 180f * s, row.height), item.Name, menuFont, 17f * s, active ? Color.white : Soft);

                var control = new Rect(201f * s, row.y, right - 201f * s, row.height);
                if (item.Info)
                    Write(control, item.Live(), menuFont, 17f * s, Soft, TextAnchor.MiddleCenter);
                else if (item.On != null)
                {
                    bool on = item.On();
                    for (int side = 0; side < 2; side++)
                    {
                        bool isOn = side == 0;
                        var box = new Rect(control.x + side * control.width / 2f, control.y, control.width / 2f, control.height);
                        if (on == isOn) Outline(box, Soft, 2f * s);
                        Write(box, isOn ? "On" : "Off", menuFont, 17f * s, on == isOn ? Color.white : Dim, TextAnchor.MiddleCenter);
                        if (Click(box)) { selected = i; if (on != isOn) item.Select(); }
                    }
                }
                else if (item.Fill != null)
                {
                    var bar = new Rect(control.x, control.y, 243f * s, control.height);
                    Outline(bar, Dim, 2f * s);
                    Fill(new Rect(bar.x + 3f * s + item.Fill() * (bar.width - 14f * s), bar.y + 4f * s, 8f * s, bar.height - 8f * s), Soft);
                    Write(new Rect(bar.xMax, bar.y, right - bar.xMax, bar.height), item.Value(), menuFont, 16f * s, Soft, TextAnchor.MiddleRight);
                    if (Click(control)) { selected = i; item.Adjust(Event.current.mousePosition.x < bar.center.x ? -1 : 1); }
                }
                else if (item.Value != null)
                {
                    Write(control, "\u25C0", menuFont, 19f * s, Soft);
                    Write(control, item.Value(), menuFont, 17f * s, Soft, TextAnchor.MiddleCenter);
                    Write(control, "\u25B6", menuFont, 19f * s, Soft, TextAnchor.MiddleRight);
                    if (Click(control)) { selected = i; item.Adjust(Event.current.mousePosition.x < control.center.x ? -1 : 1); }
                }
                else if (item.Button == "Open")
                {
                    Write(control, ">", headerFont, 26f * s, active ? Yellow : Dim, TextAnchor.MiddleRight, FontStyle.Bold);
                    if (Click(row)) { selected = i; item.Select(); }
                }
                else
                {
                    var box = new Rect(control.x + control.width / 2f, control.y, control.width / 2f, control.height);
                    Outline(box, active ? Soft : Dim, 2f * s);
                    Write(box, item.Live != null ? item.Live() : item.Button, menuFont, 17f * s, active ? Color.white : Soft, TextAnchor.MiddleCenter);
                    if (Click(box)) { selected = i; item.Select(); }
                }
                if (!menuOpen || items != shown) return;
            }


            float footer = height - 94f * s;
            Fill(new Rect(left, footer, right - left, Mathf.Max(1f, s)), Dim);
            Fill(new Rect(left, footer, 48f * s, 3f * s), Yellow);
            Write(new Rect(left, footer + 6f * s, right - left, 28f * s),
                  "MADE WITH <color=#EDFF00>\u2665</color> BY <color=#1ADEC2>PALECACHE</color>",
                  titleFont, 18f * s, Soft, TextAnchor.MiddleCenter, FontStyle.BoldAndItalic);
            var back = new Rect(left, height - 52f * s, 85f * s, 31f * s);
            Prompt(back, "B", "BACK", s);
            Prompt(new Rect(back.xMax + 18f * s, back.y, 105f * s, back.height), "A", "SELECT", s);
            if (Click(back)) { if (watched != null) StopSpectating(); else if (mainItems != null) GoBack(); else CloseMenu(false); }
        }
    }
}
