using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;
using Object = UnityEngine.Object;

namespace Zhuzbai.Platformer.Editor
{
    internal static class GameAudioMixerSetup
    {
        private const string Path = "Assets/Audio/GameAudioMixer.mixer";
        private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        internal static AudioMixer Ensure()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
            if (mixer != null) return mixer;

            // Unity's public mixer API supports playback. The editor controllers author native sub-assets.
            var type = TypeCache.GetTypesDerivedFrom<AudioMixer>()
                .Single(candidate => candidate.FullName == "UnityEditor.Audio.AudioMixerController");
            mixer = (AudioMixer)type.GetMethod("CreateMixerControllerAtPath", BindingFlags.Public | BindingFlags.Static)
                .Invoke(null, new object[] { Path });

            var master = (Object)Get(mixer, "masterGroup");
            var music = AddGroup(mixer, master, "Music");
            var tracks = AddGroup(mixer, music, "Tracks");
            var sfx = AddGroup(mixer, master, "SFX");
            var ui = AddGroup(mixer, master, "UI");
            ExposeVolumes(mixer, master, music, sfx);

            var normal = (AudioMixerSnapshot)((Array)Get(mixer, "snapshots")).GetValue(0);
            normal.name = "Normal";
            var paused = (AudioMixerSnapshot)Activator.CreateInstance(normal.GetType(), Members, null, new object[] { mixer }, null);
            paused.name = "Paused";
            AssetDatabase.AddObjectToAsset(paused, mixer);
            var snapshots = Array.CreateInstance(normal.GetType(), 2);
            snapshots.SetValue(normal, 0);
            snapshots.SetValue(paused, 1);
            Set(mixer, "snapshots", snapshots);
            Set(mixer, "startSnapshot", normal);
            Set(mixer, "TargetSnapshot", normal);
            mixer.updateMode = AudioMixerUpdateMode.UnscaledTime;

            var effectType = ((Array)Get(tracks, "effects")).GetType().GetElementType();
            var lowpass = (Object)Activator.CreateInstance(effectType, Members, null, new object[] { "Lowpass" }, null);
            AssetDatabase.AddObjectToAsset(lowpass, mixer);
            Call(lowpass, "PreallocateGUIDs");
            Call(tracks, "InsertEffect", lowpass, 1);
            var cutoff = Call(lowpass, "GetGUIDForParameter", "Cutoff freq");
            if (cutoff.Equals(default(GUID))) throw new InvalidOperationException("Unity Lowpass cutoff parameter is missing.");
            var trackVolume = Call(tracks, "GetGUIDForVolume");
            Call(normal, "SetValue", trackVolume, 0f);
            Call(paused, "SetValue", trackVolume, -6f);
            Call(normal, "SetValue", cutoff, 22000f);
            Call(paused, "SetValue", cutoff, 800f);

            SetDefaultView(mixer, new[] { master, music, tracks, sfx, ui });
            foreach (var asset in new Object[] { mixer, master, music, tracks, sfx, ui, normal, paused, lowpass })
                EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(Path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
        }

        private static Object AddGroup(AudioMixer mixer, Object parent, string name)
        {
            var group = (Object)Call(mixer, "CreateNewGroup", name, false);
            Call(mixer, "AddChildToParent", group, parent);
            return group;
        }

        internal static void ValidateConfiguration()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(Path);
            if (mixer == null || mixer.updateMode != AudioMixerUpdateMode.UnscaledTime)
                throw new InvalidOperationException("The game mixer must use unscaled time.");
            var tracks = mixer.FindMatchingGroups("Music/Tracks").Single();
            var filter = ((Array)Get(tracks, "effects")).Cast<Object>()
                .Single(effect => (string)Get(effect, "effectName") == "Lowpass");
            object volume = Call(tracks, "GetGUIDForVolume");
            object cutoff = Call(filter, "GetGUIDForParameter", "Cutoff freq");
            CheckSnapshot(mixer.FindSnapshot("Normal"), volume, cutoff, 0f, 22000f);
            CheckSnapshot(mixer.FindSnapshot("Paused"), volume, cutoff, -6f, 800f);
        }

        private static void CheckSnapshot(AudioMixerSnapshot snapshot, object volume, object cutoff, float db, float hz)
        {
            if (snapshot == null) throw new InvalidOperationException("Missing game audio snapshot.");
            object[] gain = { volume, 0f };
            object[] frequency = { cutoff, 0f };
            if (!(bool)Call(snapshot, "GetValue", gain) || !(bool)Call(snapshot, "GetValue", frequency) ||
                !Mathf.Approximately((float)gain[1], db) || !Mathf.Approximately((float)frequency[1], hz))
                throw new InvalidOperationException("Unexpected Tracks gain or cutoff in " + snapshot.name);
        }

        private static void ExposeVolumes(AudioMixer mixer, params Object[] groups)
        {
            string[] names = { "MasterVol", "MusicVol", "SFXVol" };
            var type = Get(mixer, "exposedParameters").GetType().GetElementType();
            var parameters = Array.CreateInstance(type, groups.Length);
            for (int i = 0; i < groups.Length; i++)
            {
                object parameter = Activator.CreateInstance(type);
                type.GetField("guid").SetValue(parameter, Call(groups[i], "GetGUIDForVolume"));
                type.GetField("name").SetValue(parameter, names[i]);
                parameters.SetValue(parameter, i);
            }
            Set(mixer, "exposedParameters", parameters);
        }

        private static void SetDefaultView(AudioMixer mixer, Object[] groups)
        {
            var type = Get(mixer, "views").GetType().GetElementType();
            object view = Activator.CreateInstance(type);
            type.GetField("name").SetValue(view, "All");
            var guids = groups.Select(group => (GUID)Get(group, "groupID")).ToArray();
            type.GetField("guids").SetValue(view, guids);
            var views = Array.CreateInstance(type, 1);
            views.SetValue(view, 0);
            Set(mixer, "views", views);
            Set(mixer, "currentViewIndex", 0);
        }

        private static object Get(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetProperty(name, Members).SetValue(target, value);
        private static object Call(object target, string name, params object[] args) =>
            target.GetType().GetMethod(name, Members).Invoke(target, args);
    }
}

