using System.Linq;
using UnityEditor;
using UnityEngine;

// Adds the sound scripts to the boss, enemy and player prefabs and fills in their clips.
// Safe to run again: Tools > Audio > Set Up Sounds. It resets those sounds to the values below.
public static class AudioSetup
{
    private const string Sfx = "Assets/Audio/SFX/";
    private const string Recordings = "Assets/Audio/Recordings/";
    private const string Music = "Assets/Audio/Music/";

    [MenuItem("Tools/Audio/Set Up Sounds")]
    public static void Run()
    {
        SetUpMusicImport("boss_music_intro");
        SetUpMusicImport("boss_music_loop");

        Edit("Assets/Boss/Prefabs/CinderWyrmBoss.prefab", root =>
        {
            var audio = Get<DragonAudio>(root);
            Set(audio, "firstRoar", 1f, 0f, 0f, Recordings + "dragon_roar");
            Set(audio, "roar", 0.95f, 0.06f, 0f, Recordings + "dragon_roar_short");
            Set(audio, "death", 1f, 0f, 0f, Recordings + "dragon_roar");
            Set(audio, "bite", 0.9f, 0.05f, 0.24f, Sfx + "Dragon/dragon_bite");
            Set(audio, "tailSwipe", 0.9f, 0.05f, 0.25f, Sfx + "Dragon/dragon_tail_swipe");
            Set(audio, "fireCharge", 0.8f, 0f, 0f, Sfx + "Dragon/dragon_fire_charge");
            Set(audio, "fireBreath", 1f, 0f, 0f, Sfx + "Dragon/dragon_fire_breath_loop");
            Set(audio, "fireball", 0.8f, 0.08f, 0f, Sfx + "Dragon/fireball_launch");
            Set(audio, "fireballHit", 0.8f, 0.08f, 0f, Sfx + "Dragon/fireball_explosion");
            Set(audio, "burningGround", 0.5f, 0f, 0f, Sfx + "Dragon/acid_sizzle_loop");
            Set(audio, "wingFlap", 0.6f, 0.08f, 0f, Sfx + "Dragon/wing_flap_1", Sfx + "Dragon/wing_flap_2");
            Set(audio, "land", 1f, 0.05f, 0f, Sfx + "Dragon/dragon_land");
            Set(audio, "slump", 1f, 0.05f, 0.9f, Sfx + "Dragon/dragon_land");
            SetPitch(audio, "death", 0.8f);
            AddMusic(root);
        });

        Edit("Assets/Boss/Prefabs/SentinelBoss.prefab", root =>
        {
            var audio = Get<SentinelAudio>(root);
            Set(audio, "awaken", 0.9f, 0f, 0f, Sfx + "Sentinel/sentinel_awaken");
            Set(audio, "slam", 1f, 0.05f, 0f, Sfx + "Sentinel/sentinel_slam");
            Set(audio, "chargeWindup", 0.8f, 0f, 0f, Sfx + "Sentinel/sentinel_charge_windup");
            Set(audio, "charge", 0.9f, 0.05f, 0f, Sfx + "Sentinel/sentinel_charge");
            Set(audio, "shoot", 0.8f, 0.05f, 0f, Sfx + "Sentinel/sentinel_shoot_1", Sfx + "Sentinel/sentinel_shoot_2");
            Set(audio, "phaseChange", 0.8f, 0f, 0f, Sfx + "Sentinel/sentinel_phase_change");
            Set(audio, "destroyed", 1f, 0f, 0f, Sfx + "Sentinel/sentinel_destroyed");
            AddMusic(root);
        });

        Edit("Assets/Enemies/Skeleton/Skeleton.prefab", root =>
        {
            var audio = Get<EnemySounds>(root);
            Set(audio, "spawn", 0.5f, 0.1f, 0f, Versions("Enemies/bone_rattle", 3));
            Set(audio, "attack", 0.7f, 0.08f, 0f, Versions("Enemies/sword_swing", 3));
            Set(audio, "attackHit", 0.7f, 0.08f, 0.15f, Versions("Enemies/sword_hit", 2));
            Set(audio, "hurt", 0.8f, 0.1f, 0f, Versions("Enemies/bone_rattle", 3));
            Set(audio, "death", 0.9f, 0.08f, 0f, Sfx + "Enemies/skeleton_death");
        });

        Edit("Assets/Enemies/EmberWhelp/EmberWhelp.prefab", root =>
        {
            var audio = Get<EnemySounds>(root);
            Set(audio, "spawn", 0.5f, 0.1f, 0f, Recordings + "whelp_cry");
            Set(audio, "attack", 0.7f, 0.08f, 0f, Versions("Enemies/whelp_bite", 2));
            Set(audio, "attackHit", 0f, 0f, 0f);
            Set(audio, "hurt", 0.5f, 0.1f, 0f, Versions("Enemies/whelp_screech", 2));
            Set(audio, "death", 0.7f, 0.08f, 0f, Recordings + "whelp_cry");
            SetPitch(audio, "death", 1.25f);
        });

        Edit("Assets/Player/Prefabs/FirstPersonPlayer.prefab", root =>
            Set(Get<PlayerHurtSound>(root), "hurt", 0.7f, 0.05f, 0f, Recordings + "player_hurt_recording"));

        AssetDatabase.SaveAssets();
        Debug.Log("AudioSetup: finished.");
    }

    private static string[] Versions(string name, int count) =>
        Enumerable.Range(1, count).Select(i => Sfx + name + "_" + i).ToArray();

    private static void AddMusic(GameObject root)
    {
        var settings = new SerializedObject(Get<BossMusic>(root));
        settings.FindProperty("intro").objectReferenceValue = Clip(Music + "boss_music_intro");
        settings.FindProperty("loop").objectReferenceValue = Clip(Music + "boss_music_loop");
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Edit(string path, System.Action<GameObject> change)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        change(root);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static T Get<T>(GameObject root) where T : Component =>
        root.TryGetComponent(out T found) ? found : root.AddComponent<T>();

    private static AudioClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path + ".wav");
        if (clip == null)
            Debug.LogError("AudioSetup: missing " + path + ".wav");
        return clip;
    }

    private static void Set(Component target, string field, float volume, float variation, float delay, params string[] paths)
    {
        var settings = new SerializedObject(target);
        SerializedProperty sound = settings.FindProperty(field);
        SerializedProperty clips = sound.FindPropertyRelative("clips");
        clips.arraySize = paths.Length;
        for (int i = 0; i < paths.Length; i++)
            clips.GetArrayElementAtIndex(i).objectReferenceValue = Clip(paths[i]);
        sound.FindPropertyRelative("volume").floatValue = volume;
        sound.FindPropertyRelative("pitch").floatValue = 1f;
        sound.FindPropertyRelative("pitchVariation").floatValue = variation;
        sound.FindPropertyRelative("delay").floatValue = delay;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetPitch(Component target, string field, float pitch)
    {
        var settings = new SerializedObject(target);
        settings.FindProperty(field).FindPropertyRelative("pitch").floatValue = pitch;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    // Music is long, so keep it compressed in memory instead of unpacking all of it.
    private static void SetUpMusicImport(string name)
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(Music + name + ".wav");
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.CompressedInMemory;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }
}
