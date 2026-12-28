using System;
using System.Collections.Generic;
using System.Linq;
using MelonLoader;
using UnityEngine;

namespace WaypointTeleport
{
    public partial class Mod
    {
        
        static readonly (string Name, string Field, string Bank)[] SledSounds =
        {
            ("Stock", null, null), ("Patriot", "Patriot", "PATRIOT9R"), ("Triple 700", "Triple", "TRIPLE700"),
            ("E-TEC 850", "EteckGgbQuiet", "ETEC850NA_GGB"), ("Liberty 700", "Liberty", "LIBERTY700"),
            ("ACE 900", "Ace", "ACE900"), ("Cat 2-Stroke", "CTEC2", "KITTY858"),
            ("Cat 4-Stroke", "CTEC4", "AC4_STROKE"), ("Twin 700", "Twin700", "PATRIOT650")
        };
        
        const string StartNow = "FJHDGOGJFHF", StopNow = "GGMKGOMPALI";

        MelonPreferences_Entry<int> sledSound;
        Component soundPlayer;
        object stockStart, stockStop;
        float soundAt;
        bool soundFailed;
        string soundNote;

      
        void SoundNote(string note)
        {
            if (note == soundNote) return;
            soundNote = note;
            LoggerInstance.Msg($"Sled sound: {note}");
        }

        int SledSoundIndex => Mathf.Clamp(sledSound.Value, 0, SledSounds.Length - 1);

        void InitSledSound(MelonPreferences_Category category) => sledSound = category.CreateEntry("SledSound", 0);

        Item SledSoundRow() => new Item
        {
            Name = "Sled Sound", Value = () => soundFailed ? "Failed" : SledSounds[SledSoundIndex].Name,
            Adjust = d =>
            {
                sledSound.Value = (SledSoundIndex + d + SledSounds.Length) % SledSounds.Length;
                soundFailed = false;
                soundAt = 0f;
                soundNote = null;
                LoggerInstance.Msg($"Sled sound picked: {SledSounds[SledSoundIndex].Name}");
            }
        };

       
        void SledSoundUpdate()
        {
            if (soundFailed || Time.unscaledTime < soundAt) return;
            soundAt = Time.unscaledTime + 0.5f;
            if (funSled == null) { SoundNote("no sled found"); return; }
            try
            {
                var controller = funSled.GetComponent("SnowmobileController");
                if (controller == null) { SoundNote("no controller on sled"); return; }
                var player = funSled.root.GetComponentsInChildren<MonoBehaviour>(true)
                .FirstOrDefault(m => m != null && m.GetType().Name == "EngineSoundControllerWwise");
                if (player == null) { SoundNote("no Wwise sound controller"); return; }
                var type = player.GetType();
                var startField = FieldIn(type, StartNow);
                var stopField = FieldIn(type, StopNow);
                var start = startField.GetValue(player);
                var stop = stopField.GetValue(player);
                if (start == null || stop == null) { SoundNote("the game has no current start/stop sound set"); return; }
                if (player != soundPlayer)
                {
                    soundPlayer = player;
                    var engineType = FieldIn(controller.GetType(), "KJFNKMCOKLL")?.GetValue(controller);
                    var current = Get(engineType, "engineAudioType");
                    if (current != null)
                        LoggerInstance.Msg($"Sled sound type {current}, game's list: {string.Join(", ", Enum.GetNames(current.GetType()))}");
                    stockStart = start;
                    stockStop = stop;
                }
                string prefix = SledSounds[SledSoundIndex].Field;
                var wantedStart = prefix == null ? stockStart : FieldIn(type, prefix + "StartEvent").GetValue(player);
                var wantedStop = prefix == null ? stockStop : FieldIn(type, prefix + "StopEvent").GetValue(player);
                if (ReferenceEquals(start, wantedStart)) { SoundNote($"already playing {start}"); return; }

                bool running = FieldIn(controller.GetType(), "isEngineOn")?.GetValue(controller) as bool? ?? true;
                if (prefix != null) LoadEngineBank("SB_Local_" + SledSounds[SledSoundIndex].Bank);
                if (running) PostEngine(stop, player.gameObject);
                startField.SetValue(player, wantedStart);
                stopField.SetValue(player, wantedStop);
                if (running) PostEngine(wantedStart, player.gameObject);
                LoggerInstance.Msg($"Sled sound swapped: {start} -> {wantedStart}, engine running {running}");
            }
            catch (Exception e)
            {
                soundFailed = true;
                LoggerInstance.Warning($"Sled sound failed: {e}");
            }
        }

        void LoadEngineBank(string bank)
        {
            var engine = AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("AkUnitySoundEngine") ?? a.GetType("AkSoundEngine")).FirstOrDefault(t => t != null);
            var load = engine?.GetMethod("LoadBank", new[] { typeof(string), typeof(uint).MakeByRefType() });
            if (load == null) throw new MissingMethodException("Wwise LoadBank not found");
            var result = load.Invoke(null, new object[] { bank, 0u });
            LoggerInstance.Msg($"Sled sound bank {bank}: {result}");
        }

        
        void PostEngine(object wwiseEvent, GameObject source)
        {
            var id = wwiseEvent.GetType().GetMethod("Post", new[] { typeof(GameObject) }).Invoke(wwiseEvent, new object[] { source });
            LoggerInstance.Msg($"Sled sound posted {wwiseEvent} on {source.name}: playing ID {id}");
        }
    }
}
