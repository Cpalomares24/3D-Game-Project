using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Tools > Boss > Build Dragon Preview Scene
// Sets up the Cinder Wyrm model (material from the baked textures, animations,
// animator) and drops it into a dark lava-lit scene so we can look at it.
// In Play mode, Space / 1-9 flip through the animations.
public static class DragonPreviewBuilder
{
    internal const string ModelPath = "Assets/Boss/Models/CinderWyrm.fbx";
    private const string TextureFolder = "Assets/Boss/Models/Textures/";
    private const string MaterialPath = "Assets/Boss/Materials/CinderWyrm.mat";
    private const string ScenePath = "Assets/Scenes/DragonPreview.unity";
    private const string ControllerPath = "Assets/Boss/Animation/CinderWyrmAnimator.controller";
    private static readonly string[] LoopingClips = { "Idle", "Walk", "Fly" };

    [MenuItem("Tools/Boss/Build Dragon Preview Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        Material material = SetUpMaterial();
        SetUpModel(material);
        AnimatorController controller = BuildAnimator();
        BuildScene(controller);
    }

    internal static Material SetUpMaterial()
    {
        // the normal map has to be flagged as one or the bumps come out wrong
        var normalImporter = (TextureImporter)AssetImporter.GetAtPath(TextureFolder + "CinderWyrm_Normal.png");
        if (normalImporter.textureType != TextureImporterType.NormalMap)
        {
            normalImporter.textureType = TextureImporterType.NormalMap;
            normalImporter.SaveAndReimport();
        }

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, MaterialPath);
        }

        mat.SetTexture("_BaseMap", Load("CinderWyrm_Albedo"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BumpMap", Load("CinderWyrm_Normal"));
        mat.SetFloat("_BumpScale", 1f);
        mat.EnableKeyword("_NORMALMAP");

        // lava cracks and eyes glow, pushed above 1 so bloom picks them up
        mat.SetTexture("_EmissionMap", Load("CinderWyrm_Emission"));
        mat.SetColor("_EmissionColor", new Color(1f, 0.55f, 0.3f) * 2.2f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;

        mat.SetFloat("_Metallic", 0.2f);
        mat.SetFloat("_Smoothness", 0.55f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    private static Texture2D Load(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TextureFolder + name + ".png");
    }

    internal static void SetUpModel(Material material)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "CinderWyrm"), material);
        importer.SaveAndReimport();

        // Blender names the clips "DragonRig|Idle", keep just "Idle" and loop the ones that should
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = clip.name.Split('|').Last();
            clip.loopTime = LoopingClips.Contains(clip.name);
        }
        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    internal static AnimatorController BuildAnimator()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ControllerPath));
        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__"))
            .ToArray();

        // one state per clip, the boss script plays them by name
        foreach (AnimationClip clip in clips)
        {
            AnimatorState state = machine.AddState(clip.name);
            state.motion = clip;
            if (clip.name == "Idle")
                machine.defaultState = state;
        }

        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void BuildScene(AnimatorController controller)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // dark, warm ambient so the lava glow does most of the work
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.16f, 0.16f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.012f;
        RenderSettings.fogColor = new Color(0.07f, 0.04f, 0.035f);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(8f, 1f, 8f);
        var groundMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        groundMat.SetColor("_BaseColor", new Color(0.06f, 0.05f, 0.05f));
        groundMat.SetFloat("_Smoothness", 0.15f);
        ground.GetComponent<Renderer>().sharedMaterial = groundMat;

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var dragon = (GameObject)PrefabUtility.InstantiatePrefab(model);
        dragon.name = "CinderWyrm";
        Animator animator = dragon.GetComponent<Animator>();
        if (animator == null)
            animator = dragon.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        var preview = dragon.AddComponent<DragonAnimationPreview>();
        var previewSettings = new SerializedObject(preview);
        previewSettings.FindProperty("autoAdvance").floatValue = 4f;
        previewSettings.ApplyModifiedPropertiesWithoutUndo();

        // cool moonlight from the front plus a strong orange backlight, like the render
        Light key = new GameObject("Moonlight").AddComponent<Light>();
        key.type = LightType.Directional;
        key.color = new Color(0.55f, 0.65f, 1f);
        key.intensity = 0.6f;
        key.shadows = LightShadows.Soft;
        key.transform.rotation = Quaternion.Euler(35f, 145f, 0f);

        Light rim = new GameObject("Backlight").AddComponent<Light>();
        rim.type = LightType.Directional;
        rim.color = new Color(1f, 0.45f, 0.15f);
        rim.intensity = 1.6f;
        rim.transform.rotation = Quaternion.Euler(30f, -20f, 0f);

        // soft fill from the camera side so the wing facing us isn't lost in shadow
        Light fill = new GameObject("FillLight").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(1f, 0.7f, 0.55f);
        fill.intensity = 0.7f;
        fill.transform.rotation = Quaternion.LookRotation(new Vector3(-15f, -6f, -20f));

        Light lava = new GameObject("LavaGlow").AddComponent<Light>();
        lava.type = LightType.Point;
        lava.color = new Color(1f, 0.35f, 0.08f);
        lava.intensity = 12f;
        lava.range = 12f;
        lava.transform.position = new Vector3(0f, 0.8f, 3f);

        Light mouth = new GameObject("MouthFire").AddComponent<Light>();
        mouth.type = LightType.Point;
        mouth.color = new Color(1f, 0.5f, 0.12f);
        mouth.intensity = 6f;
        mouth.range = 5f;
        mouth.transform.position = new Vector3(0f, 7.3f, 6.9f);

        Camera cam = new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.1f, 0.055f, 0.045f);
        cam.fieldOfView = 45f;
        // same angle as the Blender render: low, front-left, both wings visible
        cam.transform.position = new Vector3(14f, 1.6f, 19.5f);
        cam.transform.LookAt(new Vector3(-1.6f, 5f, -0.5f));
        cam.gameObject.AddComponent<AudioListener>();
        var camData = cam.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        // bloom so the glowing cracks and eyes actually glow
        var volumeObject = new GameObject("PostProcessing");
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        Directory.CreateDirectory("Assets/Scenes/DragonPreview");
        const string profilePath = "Assets/Scenes/DragonPreview/DragonPreviewPostFX.asset";
        AssetDatabase.DeleteAsset(profilePath);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, profilePath);

        // the effects have to be saved inside the profile asset or they vanish on reload
        var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
        bloom.intensity.Override(1.2f);
        bloom.threshold.Override(1f);
        AssetDatabase.AddObjectToAsset(bloom, profile);
        var tonemap = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
        tonemap.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
        AssetDatabase.AddObjectToAsset(tonemap, profile);
        volume.sharedProfile = profile;

        AssetDatabase.CreateAsset(groundMat, "Assets/Scenes/DragonPreview/DragonPreviewGround.mat");
        AssetDatabase.SaveAssets();

        EditorSceneManager.SaveScene(scene, ScenePath);
        Selection.activeGameObject = dragon;
        if (SceneView.lastActiveSceneView != null)
            SceneView.lastActiveSceneView.FrameSelected();
        Debug.Log("Dragon preview scene built: " + ScenePath);
    }
}
