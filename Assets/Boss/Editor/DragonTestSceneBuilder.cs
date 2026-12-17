using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Tools > Boss > Build Dragon Test Scene
// Builds the playable Cinder Wyrm boss (prefab with hit zones, glows and fire)
// and a test arena with the placeholder player, camera and HUD.
// Left click shoots like an arrow, so the weak spots can be tested without the real bow.
public static class DragonTestSceneBuilder
{
    private const string PrefabPath = "Assets/Boss/Prefabs/CinderWyrmBoss.prefab";
    private const string FireMaterialPath = "Assets/Boss/Materials/DragonFire.mat";
    private const string ScenePath = "Assets/Scenes/DragonTest.unity";
    private const string SceneFolder = "Assets/Scenes/DragonTest";
    private const float BossMaxHealth = 1500f;
    private const float PlayerMaxHealth = 100f;
    private const float ArenaRadius = 26f;

    // bone, where the zone ends (another bone, or a point given in Blender coordinates), thickness, part
    private struct Zone
    {
        public string bone;
        public string endBone;
        public Vector3 endPoint;
        public float radius;
        public DragonHitZone.Part part;

        public Zone(string bone, string endBone, float radius, DragonHitZone.Part part)
        {
            this.bone = bone;
            this.endBone = endBone;
            endPoint = Vector3.zero;
            this.radius = radius;
            this.part = part;
        }

        public Zone(string bone, Vector3 blenderEnd, float radius, DragonHitZone.Part part)
        {
            this.bone = bone;
            endBone = null;
            endPoint = blenderEnd;
            this.radius = radius;
            this.part = part;
        }
    }

    [MenuItem("Tools/Boss/Build Dragon Test Scene")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        AssetDatabase.Refresh();
        Material material = DragonPreviewBuilder.SetUpMaterial();
        DragonPreviewBuilder.SetUpModel(material);
        AnimatorController controller = DragonPreviewBuilder.BuildAnimator();
        GameObject prefab = BuildPrefab(controller);
        BuildScene(prefab);
        Debug.Log("Dragon test scene built: " + ScenePath);
    }

    // ------------------------------------------------------------ boss prefab

    private static GameObject BuildPrefab(AnimatorController controller)
    {
        Directory.CreateDirectory("Assets/Boss/Prefabs");

        var root = new GameObject("CinderWyrmBoss");
        var body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;   // moved by script, but lets its colliders move cleanly

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(DragonPreviewBuilder.ModelPath));
        model.name = "Model";
        model.transform.SetParent(root.transform, false);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
            animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var health = root.AddComponent<Health>();
        SetFloat(health, "maxHealth", BossMaxHealth);
        var dragon = root.AddComponent<DragonController>();
        SetObject(dragon, "animator", animator);
        SetFloat(dragon, "arenaRadius", ArenaRadius);

        // Unity opens the model in one of its animation poses, so snap it back to the
        // rest pose before lining the hit zones up with the bones
        AnimationClip rest = System.Array.Find(
            AssetDatabase.LoadAllAssetsAtPath(DragonPreviewBuilder.ModelPath),
            a => a is AnimationClip c && c.name == "Rest") as AnimationClip;
        if (rest != null)
            rest.SampleAnimation(model, 0f);
        else
            Debug.LogWarning("No Rest clip on the dragon model, hit zones may be off");

        // quick check that Blender -> Unity coordinates line up with the bones
        Transform headBone = FindBone(model.transform, "Head");
        Vector3 expected = FromBlender(model.transform, new Vector3(0f, -4.4f, 7.85f));
        if (headBone == null || Vector3.Distance(headBone.position, expected) > 0.2f)
            Debug.LogWarning($"Dragon bones are not where expected (head at {headBone?.position}, expected {expected})");
        Transform leftWing = FindBone(model.transform, "WingFore.L");
        Vector3 expectedWing = FromBlender(model.transform, new Vector3(3.6f, -0.6f, 6.9f));
        if (leftWing == null || Vector3.Distance(leftWing.position, expectedWing) > 0.2f)
            Debug.LogWarning($"Dragon wing is not where expected (at {leftWing?.position}, expected {expectedWing})");

        AddHitZones(model.transform, dragon);

        // throat glows before fire breath, chest glows while the heart is exposed
        // positions are in Blender coordinates, just in front of the skin
        Light throat = AddGlow(model.transform, "Neck3", "ThroatGlow", new Vector3(0f, -4.3f, 6f),
            new Vector3(0.9f, 1.5f, 0.7f), new Color(1f, 0.45f, 0.1f), 6f);
        Light heart = AddGlow(model.transform, "Chest", "HeartGlow", new Vector3(0f, -3.3f, 3.4f),
            new Vector3(1.3f, 1.3f, 0.8f), new Color(1f, 0.25f, 0.08f), 7f);
        SetObject(dragon, "throatGlow", throat);
        SetObject(dragon, "heartGlow", heart);

        SetObject(dragon, "fireEffect", CreateFireEffect(root.transform));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        AudioSetup.Run();   // the new prefab needs its sounds back
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void AddHitZones(Transform model, DragonController dragon)
    {
        var armor = DragonHitZone.Part.Armor;
        var zones = new System.Collections.Generic.List<Zone>
        {
            new Zone("Head", new Vector3(0f, -7.65f, 7.75f), 0.75f, DragonHitZone.Part.Head),
            new Zone("Jaw", new Vector3(0f, -7.3f, 6.7f), 0.42f, DragonHitZone.Part.Head),
            new Zone("Neck5", "Head", 0.8f, armor),
            new Zone("Neck4", "Neck5", 0.88f, DragonHitZone.Part.Throat),
            new Zone("Neck3", "Neck4", 0.98f, DragonHitZone.Part.Throat),
            new Zone("Neck2", "Neck3", 1.1f, armor),
            new Zone("Neck1", "Neck2", 1.3f, armor),
            new Zone("Chest", "Neck1", 1.55f, DragonHitZone.Part.Chest),
            new Zone("Spine", "Chest", 1.65f, armor),
            new Zone("Hips", "Spine", 1.45f, armor),
            new Zone("Tail1", "Tail2", 0.95f, armor),
            new Zone("Tail2", "Tail3", 0.65f, armor),
            new Zone("Tail3", "Tail4", 0.48f, armor),
            new Zone("Tail4", "Tail5", 0.35f, armor),
            new Zone("Tail5", "Tail6", 0.25f, armor),
        };

        foreach (string side in new[] { "L", "R" })
        {
            float s = side == "L" ? 1f : -1f;
            var wing = side == "L" ? DragonHitZone.Part.LeftWing : DragonHitZone.Part.RightWing;

            zones.Add(new Zone($"FrontLeg.{side}", $"FrontShin.{side}", 0.55f, armor));
            zones.Add(new Zone($"FrontShin.{side}", $"FrontFoot.{side}", 0.4f, armor));
            zones.Add(new Zone($"HindLeg.{side}", $"HindShin.{side}", 0.75f, armor));
            zones.Add(new Zone($"HindShin.{side}", $"HindFoot.{side}", 0.48f, armor));
            zones.Add(new Zone($"WingArm.{side}", $"WingFore.{side}", 0.4f, wing));
            zones.Add(new Zone($"WingFore.{side}", new Vector3(6.6f * s, 0.6f, 8.6f), 0.3f, wing));

            // fat capsules along each finger cover the wing skin between them
            Vector3[] tips = { new Vector3(11.8f, 1f, 7.4f), new Vector3(11f, 4f, 5.4f),
                               new Vector3(8.8f, 6.3f, 3.9f), new Vector3(5.6f, 6f, 3.6f) };
            for (int i = 0; i < tips.Length; i++)
            {
                Vector3 tip = new Vector3(tips[i].x * s, tips[i].y, tips[i].z);
                zones.Add(new Zone($"Finger{i + 1}.{side}", tip, 0.9f, wing));
            }
        }

        foreach (Zone zone in zones)
        {
            Transform bone = FindBone(model, zone.bone);
            if (bone == null)
            {
                Debug.LogWarning("Missing dragon bone: " + zone.bone);
                continue;
            }

            Vector3 start = bone.position;
            Vector3 end = zone.endBone != null ? FindBone(model, zone.endBone).position : FromBlender(model, zone.endPoint);
            Vector3 along = end - start;

            var holder = new GameObject("Hit_" + zone.bone);
            holder.transform.SetParent(bone, false);
            holder.transform.position = (start + end) * 0.5f;
            holder.transform.rotation = Quaternion.FromToRotation(Vector3.up, along.normalized);

            var capsule = holder.AddComponent<CapsuleCollider>();
            capsule.direction = 1;
            capsule.radius = zone.radius;
            capsule.height = along.magnitude + zone.radius * 2f;

            // zones get a huge health pool so an arrow can never "kill" just the zone
            var zoneHealth = holder.AddComponent<Health>();
            SetFloat(zoneHealth, "maxHealth", 100000f);

            var hitZone = holder.AddComponent<DragonHitZone>();
            var so = new SerializedObject(hitZone);
            so.FindProperty("part").enumValueIndex = (int)zone.part;
            so.FindProperty("dragon").objectReferenceValue = dragon;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // A glowing spot on the skin plus a light floating in front of it.
    // The light can't sit inside the body or it wouldn't light the outside.
    private static Light AddGlow(Transform model, string boneName, string name, Vector3 blenderSpot,
        Vector3 spotSize, Color color, float range)
    {
        Transform bone = FindBone(model, boneName);
        Vector3 spotPosition = FromBlender(model, blenderSpot);

        var glow = new GameObject(name).AddComponent<Light>();
        glow.transform.SetPositionAndRotation(spotPosition + model.forward * 1.5f, model.rotation);
        glow.transform.SetParent(bone, true);
        glow.type = LightType.Point;
        glow.color = color;
        glow.range = range;
        glow.intensity = 0f;
        glow.enabled = false;

        GameObject spot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        spot.name = name + "Spot";
        Object.DestroyImmediate(spot.GetComponent<Collider>());
        spot.transform.SetPositionAndRotation(spotPosition, model.rotation);
        spot.transform.localScale = spotSize;
        spot.transform.SetParent(glow.transform, true);
        Renderer renderer = spot.GetComponent<Renderer>();
        renderer.sharedMaterial = GlowMaterial(name, color);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.enabled = false;
        return glow;
    }

    private static Material GlowMaterial(string name, Color color)
    {
        string path = "Assets/Boss/Materials/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color * 2f);   // above 1 so bloom picks it up
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static ParticleSystem CreateFireEffect(Transform root)
    {
        var fireObject = new GameObject("FireBreath");
        fireObject.transform.SetParent(root, false);
        var fire = fireObject.AddComponent<ParticleSystem>();
        fire.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = fire.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 0.85f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(18f, 24f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 600;

        var emission = fire.emission;
        emission.rateOverTime = 160f;

        var shape = fire.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 11f;
        shape.radius = 0.25f;

        // flames swell and fade from white-hot to dark red smoke
        var size = fire.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 4f));

        var color = fire.colorOverLifetime;
        color.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f),
                new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.25f),
                new GradientColorKey(new Color(0.8f, 0.15f, 0.05f), 0.65f),
                new GradientColorKey(new Color(0.15f, 0.08f, 0.06f), 1f),
            },
            new[]
            {
                new GradientAlphaKey(0.9f, 0f),
                new GradientAlphaKey(0.75f, 0.5f),
                new GradientAlphaKey(0f, 1f),
            });
        color.color = gradient;

        var renderer = fireObject.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = FireMaterial();
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        // flickering light that only shows while the fire is going
        var lights = fire.lights;
        var lightTemplate = new GameObject("FireLight").AddComponent<Light>();
        lightTemplate.type = LightType.Point;
        lightTemplate.color = new Color(1f, 0.5f, 0.15f);
        lightTemplate.range = 6f;
        lightTemplate.intensity = 3f;
        lightTemplate.transform.SetParent(fireObject.transform, false);
        lightTemplate.enabled = false;
        lights.enabled = true;
        lights.light = lightTemplate;
        lights.ratio = 0.03f;
        lights.maxLights = 4;

        return fire;
    }

    private static Material FireMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(FireMaterialPath);
        if (mat != null)
            return mat;

        // copy URP's built-in particle material so it renders correctly in this pipeline
        var source = AssetDatabase.LoadAssetAtPath<Material>(
            "Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
        mat = source != null ? new Material(source) : new Material(Shader.Find("Sprites/Default"));
        mat.name = "DragonFire";
        AssetDatabase.CreateAsset(mat, FireMaterialPath);
        return mat;
    }

    // ------------------------------------------------------------ scene

    private static void BuildScene(GameObject bossPrefab)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Directory.CreateDirectory(SceneFolder);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.27f, 0.27f);

        var sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.85f, 0.75f);
        sun.intensity = 1.1f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "ArenaFloor";
        floor.transform.localScale = new Vector3(6f, 1f, 6f);
        var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        floorMat.SetColor("_BaseColor", new Color(0.16f, 0.13f, 0.12f));
        floorMat.SetFloat("_Smoothness", 0.1f);
        AssetDatabase.CreateAsset(floorMat, SceneFolder + "/DragonTestFloor.mat");
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // dragon at the far side of the arena, facing the player
        var boss = (GameObject)PrefabUtility.InstantiatePrefab(bossPrefab, scene);
        boss.transform.position = new Vector3(0f, 0f, 10f);
        boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "TestPlayer";
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 1f, -14f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        player.AddComponent<CharacterController>();
        var playerMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        playerMat.SetColor("_BaseColor", new Color(0.2f, 0.55f, 1f));
        AssetDatabase.CreateAsset(playerMat, SceneFolder + "/DragonTestPlayer.mat");
        player.GetComponent<Renderer>().sharedMaterial = playerMat;
        var playerHealth = player.AddComponent<Health>();
        SetFloat(playerHealth, "maxHealth", PlayerMaxHealth);
        var testPlayer = player.AddComponent<BossTestPlayer>();
        SetObject(testPlayer, "bossHealth", boss.GetComponent<Health>());

        // camera sits higher and further back than the Sentinel test, the dragon is huge
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var cam = cameraObject.AddComponent<Camera>();
        cam.farClipPlane = 300f;
        cam.fieldOfView = 75f;   // wide enough to keep it in view while it flies
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 20f, -36f);
        cameraObject.transform.LookAt(Vector3.zero);
        var follow = cameraObject.AddComponent<BossTestCamera>();
        SetObject(follow, "player", player.transform);
        SetObject(follow, "boss", boss.transform);
        var offset = new SerializedObject(follow);
        offset.FindProperty("offset").vector3Value = new Vector3(0f, 17f, -20f);
        offset.ApplyModifiedPropertiesWithoutUndo();

        var hud = new GameObject("BossTestHUD").AddComponent<BossTestHUD>();
        SetObject(hud, "playerHealth", playerHealth);
        SetObject(hud, "bossObject", boss);
        var hudSettings = new SerializedObject(hud);
        hudSettings.FindProperty("bossName").stringValue = "Cinder Wyrm";
        hudSettings.ApplyModifiedPropertiesWithoutUndo();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------ helpers

    // Blender is Z-up with the dragon facing -Y; the FBX export turns that into
    // Unity's Y-up, facing +Z, with X mirrored.
    private static Vector3 FromBlender(Transform model, Vector3 b)
    {
        return model.TransformPoint(new Vector3(-b.x, b.z, -b.y));
    }

    private static Transform FindBone(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == name)
                return t;
        }
        return null;
    }

    private static void SetFloat(Object target, string property, float value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetObject(Object target, string property, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(property).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
