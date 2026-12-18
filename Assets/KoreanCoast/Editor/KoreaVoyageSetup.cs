using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace KoreanCoast.Editor
{
    public static class KoreaVoyageSetup
    {
        private const string ModelPath = "Assets/Assets/Korea/Korea.fbx";
        private const string BoatPath = "Assets/Assets/Korea/marine_assets_21/boat_lv1/full/boat_lv1.fbx";
        private const string Output = "Assets/KoreanCoast/Generated";

        [InitializeOnLoadMethod]
        private static void Schedule() => EditorApplication.delayCall += EnsureMain;

        private static void EnsureMain()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += EnsureMain; return; }
            var scene = SceneManager.GetSceneByPath("Assets/Scenes/Main.unity");
            if (!scene.IsValid() || !scene.isLoaded || scene.GetRootGameObjects().Any(r => r.GetComponent<KoreaVoyage>() != null)) return;
            bool save = !scene.isDirty;
            try { Setup(); if (save) EditorSceneManager.SaveScene(scene); }
            catch (Exception exception) { Debug.LogException(exception); }
        }

        [MenuItem("Tools/Love and Peace/Setup Korea Voyage")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetActiveScene();
            if (scene.GetRootGameObjects().Any(r => r.GetComponent<KoreaVoyage>() != null)) return;
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null) throw new InvalidOperationException("Korea.fbx is missing.");
            if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
            if (!AssetDatabase.IsValidFolder(Output)) AssetDatabase.CreateFolder("Assets/KoreanCoast", "Generated");
            var world = new GameObject("Korea Voyage");
            SceneManager.MoveGameObjectToScene(world, scene);
            Undo.RegisterCreatedObjectUndo(world, "Setup Korea voyage");
            var map = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath), scene);
            map.transform.SetParent(world.transform, false);
            // Imported axes reverse east and north. Keep +X east and +Z north.
            map.transform.Rotate(0, 180, 0, Space.World);
            map.name = "Korea - Four Seasons";
            var meshes = map.GetComponentsInChildren<MeshFilter>().Where(m => m.name.StartsWith("Land_")).ToArray();
            if (meshes.Length == 0) throw new InvalidOperationException("No Land_ meshes found in Korea.fbx.");
            var renderers = map.GetComponentsInChildren<Renderer>();
            Bounds landBounds = meshes[0].GetComponent<Renderer>().bounds;
            foreach (var mesh in meshes) landBounds.Encapsulate(mesh.GetComponent<Renderer>().bounds);
            var seaBounds = new Bounds(new Vector3(landBounds.center.x, 0, landBounds.center.z),
                new Vector3(landBounds.size.x + 320, 100, landBounds.size.z + 320));
            var area = world.AddComponent<KoreaSailingArea>();
            area.Initialize(meshes, seaBounds, 0);
            var terrainMaterial = SaveMaterial("Korea Seasons", Shader.Find("LoveAndPeace/KoreaSeason"));
            foreach (var renderer in renderers)
                renderer.sharedMaterials = Enumerable.Repeat(terrainMaterial, renderer.sharedMaterials.Length).ToArray();
            var palettes = new Texture2D[8];
            string[] names = { "Spring", "Summer", "Autumn", "Winter" };
            for (int i = 0; i < 4; i++)
            {
                palettes[i * 2] = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/Korea/Textures/" + names[i] + ".png");
                palettes[i * 2 + 1] = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/Korea/Textures/" + names[i] + "_Rain.png");
                if (palettes[i * 2] == null || palettes[i * 2 + 1] == null) throw new InvalidOperationException("Season palette is missing.");
            }
            terrainMaterial.SetTexture("_BaseMap", palettes[0]);
            var oldPlayer = UnityEngine.Object.FindObjectsByType<KoreanCoastBoatPlayer>().FirstOrDefault(p => p.gameObject.scene == scene);
            GameObject boat = oldPlayer != null ? oldPlayer.gameObject : scene.GetRootGameObjects().FirstOrDefault(r => r.name.StartsWith("boat_lv1"));
            if (boat == null) boat = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(BoatPath), scene);
            if (oldPlayer != null) Undo.DestroyObjectImmediate(oldPlayer);
            var playerRoot = new GameObject("Player - boat_lv1") { tag = "Player" };
            playerRoot.transform.SetParent(world.transform, false);
            var visual = new GameObject("Boat Visual").transform;
            visual.SetParent(playerRoot.transform, false);
            Undo.SetTransformParent(boat.transform, visual, "Use existing boat");
            boat.transform.localPosition = Vector3.zero;
            Bounds boatBounds = BoundsOf(boat);
            boat.transform.localScale *= 8f / Mathf.Max(boatBounds.size.x, boatBounds.size.z);
            boatBounds = BoundsOf(boat);
            boat.transform.position -= new Vector3(boatBounds.center.x, boatBounds.min.y - 0.1f, boatBounds.center.z);
            boatBounds = BoundsOf(boat);
            float radius = new Vector2(boatBounds.extents.x, boatBounds.extents.z).magnitude + 0.5f;
            var spawn = new Vector3(115, 0, -350);
            int attempts = 0;
            while (!area.IsSeaPath(spawn, spawn, radius) && attempts++ < 100) spawn += new Vector3(5, 0, -2);
            if (attempts >= 100 || area.IsDangerous(spawn)) throw new InvalidOperationException("No safe boat spawn found.");
            playerRoot.transform.position = spawn;
            var player = playerRoot.AddComponent<KoreanCoastBoatPlayer>();
            player.Initialize(visual, area, radius);
            ConfigureBoatMaterials(boat);
            Camera camera = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>()).FirstOrDefault();
            if (camera == null)
            {
                var node = new GameObject("Boat Camera", typeof(Camera), typeof(AudioListener));
                SceneManager.MoveGameObjectToScene(node, scene);
                camera = node.GetComponent<Camera>();
            }
            Undo.RecordObject(camera, "Configure voyage camera");
            Undo.RecordObject(camera.transform, "Position voyage camera");
            camera.tag = "MainCamera";
            camera.orthographic = false;
            camera.fieldOfView = 45;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 3000;
            camera.clearFlags = CameraClearFlags.SolidColor;
            var follow = camera.GetComponent<KoreanCoastBoatCamera>();
            if (follow == null) follow = Undo.AddComponent<KoreanCoastBoatCamera>(camera.gameObject);
            follow.ConfigureQuarterView(playerRoot.transform, area);
            EditorUtility.SetDirty(follow);
            var sunNode = new GameObject("Voyage Sun", typeof(Light));
            sunNode.transform.SetParent(world.transform, false);
            sunNode.transform.rotation = Quaternion.Euler(55, -30, 0);
            var sun = sunNode.GetComponent<Light>();
            sun.type = LightType.Directional;
            var rain = CreateRain(world.transform);
            var hit = CreateHit(world.transform);
            CreateNorthernBoundary(world.transform, seaBounds, area.NorthernDangerZ);
            var voyage = world.AddComponent<KoreaVoyage>();
            voyage.Initialize(renderers, palettes, player, area, rain, hit, sun, camera);
            ConfigureControlsAndEncounters();
            EditorUtility.SetDirty(area);
            EditorUtility.SetDirty(player);
            EditorUtility.SetDirty(voyage);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            ValidateScene();
            Selection.activeGameObject = world;
            Debug.Log("Korea voyage ready: four seasons, rain, coastal sailing, northern hit/game over.");
        }

        private static Bounds BoundsOf(GameObject node)
        {
            var renderers = node.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
            return bounds;
        }

        [MenuItem("Tools/Love and Peace/Use Korea LV1 and Quarter View")]
        public static void UseKoreaBoatAndQuarterView()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var area = UnityEngine.Object.FindAnyObjectByType<KoreaSailingArea>();
            if (player == null || area == null) throw new InvalidOperationException("Set up the voyage scene first.");
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BoatPath);
            if (asset == null) throw new InvalidOperationException("Korea LV1 boat model is missing.");
            var visual = player.transform.Find("Boat Visual");
            if (visual == null) throw new InvalidOperationException("Boat Visual is missing.");
            var modelParent = visual.Find("Hull Motion");
            if (modelParent == null) modelParent = visual;
            var previous = Enumerable.Range(0, modelParent.childCount).Select(i => modelParent.GetChild(i).gameObject)
                .Where(node => !node.name.StartsWith("Equipment - ")).ToArray();
            var boat = (GameObject)PrefabUtility.InstantiatePrefab(asset, player.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(boat, "Use Korea LV1 boat");
            boat.transform.SetParent(modelParent, false);
            Bounds bounds = BoundsOf(boat);
            boat.transform.localScale *= 8f / Mathf.Max(bounds.size.x, bounds.size.z);
            bounds = BoundsOf(boat);
            boat.transform.position += new Vector3(visual.position.x - bounds.center.x,
                visual.position.y + 0.1f - bounds.min.y, visual.position.z - bounds.center.z);
            bounds = BoundsOf(boat);
            float radius = new Vector2(bounds.extents.x, bounds.extents.z).magnitude + 0.5f;
            ConfigureBoatMaterials(boat);
            foreach (var old in previous) Undo.DestroyObjectImmediate(old);
            Undo.RecordObject(player, "Update boat collision footprint");
            player.Initialize(visual, area, radius);
            EditorUtility.SetDirty(player);
            var camera = Camera.main;
            if (camera == null) throw new InvalidOperationException("Main camera is missing.");
            var follow = camera.GetComponent<KoreanCoastBoatCamera>();
            Undo.RecordObject(camera, "Use perspective quarter view");
            Undo.RecordObject(camera.transform, "Center camera on boat");
            Undo.RecordObject(follow, "Set quarter-view tracking");
            follow.ConfigureQuarterView(player.transform, area);
            player.ConfigureControls(camera);
            EditorUtility.SetDirty(follow);
            EditorUtility.SetDirty(camera);
            ConfigureEquipmentAndCombat();
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
            Selection.activeGameObject = player.gameObject;
        }

        [MenuItem("Tools/Love and Peace/Configure Controls and Illegal Boats")]
        public static void ConfigureControlsAndEncounters()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var area = UnityEngine.Object.FindAnyObjectByType<KoreaSailingArea>();
            var camera = Camera.main;
            if (player == null || area == null || camera == null) throw new InvalidOperationException("Voyage player, area or camera is missing.");
            Undo.RecordObject(player, "Use screen-relative boat controls");
            var visual = player.transform.Find("Boat Visual");
            if (visual != null) Undo.RecordObject(visual, "Align boat bow with movement");
            player.ConfigureControls(camera);
            var spawner = area.GetComponent<IllegalFishingBoatSpawner>();
            if (spawner == null) spawner = Undo.AddComponent<IllegalFishingBoatSpawner>(area.gameObject);
            else Undo.RecordObject(spawner, "Configure illegal fishing boats");
            spawner.Initialize(BuildIllegalBoatPrefab(), player, area, camera);
            ConfigureEquipmentAndCombat();
            EditorUtility.SetDirty(player);
            EditorUtility.SetDirty(spawner);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }

        [MenuItem("Tools/Love and Peace/Configure Equipment and Combat")]
        public static void ConfigureEquipmentAndCombat()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            var area = UnityEngine.Object.FindAnyObjectByType<KoreaSailingArea>();
            if (player == null || area == null) throw new InvalidOperationException("Voyage scene is not configured.");
            var visual = player.transform.Find("Boat Visual");
            var pivot = visual.Find("Hull Motion");
            if (pivot == null)
            {
                var children = Enumerable.Range(0, visual.childCount).Select(i => visual.GetChild(i)).ToArray();
                pivot = new GameObject("Hull Motion").transform;
                Undo.RegisterCreatedObjectUndo(pivot.gameObject, "Add animated hull pivot");
                pivot.SetParent(visual, false);
                foreach (var child in children) Undo.SetTransformParent(child, pivot, "Animate boat hull");
            }
            string[] ids = { "engine", "harpoon_gun", "hold", "lamp" };
            string[] labels = { "Engine", "Harpoon", "Hold", "Lamp" };
            Vector3[] anchors = { new Vector3(-2.6f, 0.7f, 0), new Vector3(2, 1.4f, 0), new Vector3(-0.4f, 1.2f, 0), new Vector3(0, 3.1f, 0) };
            float[] sizes = { 1.8f, 1.7f, 2, 1 };
            var visuals = new GameObject[4];
            for (int i = 0; i < ids.Length; i++)
            {
                var found = pivot.Find("Equipment - " + labels[i]);
                if (found != null) { visuals[i] = found.gameObject; continue; }
                var mount = new GameObject("Equipment - " + labels[i]);
                Undo.RegisterCreatedObjectUndo(mount, "Add boat equipment");
                mount.transform.SetParent(pivot, false);
                string folder = "Assets/Assets/Korea/marine_assets_21/gear_" + ids[i] + "/gear_" + ids[i];
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(folder + ".fbx");
                if (asset == null) throw new InvalidOperationException("Missing gear model: " + folder);
                var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, player.gameObject.scene);
                model.transform.SetParent(mount.transform, false);
                FitModel(model, sizes[i]);
                var material = SaveMaterial("Gear " + labels[i], Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "_color.png"));
                material.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(material);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                mount.transform.localPosition = anchors[i];
                visuals[i] = mount;
            }
            var lamp = visuals[3].GetComponentInChildren<Light>(true);
            if (lamp == null)
            {
                var node = new GameObject("Deck Lamp", typeof(Light));
                node.transform.SetParent(visuals[3].transform, false);
                node.transform.localRotation = Quaternion.LookRotation(new Vector3(1, -0.35f, 0));
                lamp = node.GetComponent<Light>();
                lamp.type = LightType.Spot;
                lamp.color = new Color(1, 0.76f, 0.38f);
                lamp.intensity = 8;
                lamp.range = 32;
                lamp.spotAngle = 75;
            }
            var equipment = player.GetComponent<BoatEquipment>();
            if (equipment == null) equipment = Undo.AddComponent<BoatEquipment>(player.gameObject);
            equipment.Initialize(pivot, visuals, lamp);
            var projectile = BuildHarpoonPrefab();
            var weapon = player.GetComponent<BoatHarpoon>();
            if (weapon == null) weapon = Undo.AddComponent<BoatHarpoon>(player.gameObject);
            weapon.Initialize(projectile, area, Camera.main);
            var enemy = BuildIllegalBoatPrefab();
            string enemyPath = AssetDatabase.GetAssetPath(enemy);
            var contents = PrefabUtility.LoadPrefabContents(enemyPath);
            try
            {
                contents.GetComponent<IllegalFishingBoat>().ConfigureWeapon(projectile);
                PrefabUtility.SaveAsPrefabAsset(contents, enemyPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            EditorUtility.SetDirty(equipment);
            EditorUtility.SetDirty(weapon);
            EditorUtility.SetDirty(player);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        }

        private static void FitModel(GameObject model, float size)
        {
            var bounds = BoundsOf(model);
            model.transform.localScale *= size / Mathf.Max(0.001f, Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z)));
            bounds = BoundsOf(model);
            var anchor = model.transform.parent.position;
            model.transform.position += new Vector3(anchor.x - bounds.center.x, anchor.y - bounds.min.y, anchor.z - bounds.center.z);
        }

        private static GameObject BuildHarpoonPrefab()
        {
            const string path = Output + "/HarpoonProjectile.prefab";
            var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (saved != null) return saved;
            var root = new GameObject("Harpoon Projectile");
            try
            {
                const string source = "Assets/Assets/Korea/marine_assets_21/proj_harpoon/proj_harpoon";
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(source + ".fbx"));
                model.transform.SetParent(root.transform, false);
                FitModel(model, 1.8f);
                var material = SaveMaterial("Harpoon Projectile", Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(source + "_color.png"));
                material.SetColor("_BaseColor", Color.white);
                EditorUtility.SetDirty(material);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                var trail = root.AddComponent<TrailRenderer>();
                trail.time = 0.18f;
                trail.startWidth = 0.13f;
                trail.endWidth = 0.02f;
                var trailMaterial = SaveMaterial("Harpoon Trail", Shader.Find("Universal Render Pipeline/Unlit"));
                trailMaterial.SetColor("_BaseColor", new Color(1, 0.75f, 0.25f));
                EditorUtility.SetDirty(trailMaterial);
                trail.sharedMaterial = trailMaterial;
                root.AddComponent<BoatHarpoonProjectile>();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static GameObject BuildIllegalBoatPrefab()
        {
            const string path = Output + "/IllegalFishingBoat.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null) return prefab;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets/Korea/marine_assets_21/boat_enemy/boat_enemy.fbx");
            if (source == null) throw new InvalidOperationException("boat_enemy.fbx is missing.");
            var root = new GameObject("Illegal Fishing Boat");
            try
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(source);
                model.transform.SetParent(root.transform, false);
                var bounds = BoundsOf(model);
                model.transform.localScale *= 8f / Mathf.Max(bounds.size.x, bounds.size.z);
                bounds = BoundsOf(model);
                model.transform.position -= new Vector3(bounds.center.x, bounds.min.y - 0.1f, bounds.center.z);
                var material = SaveMaterial("Illegal Boat", Shader.Find("Universal Render Pipeline/Lit"));
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/Korea/marine_assets_21/boat_enemy/boat_enemy_color.png"));
                material.SetColor("_BaseColor", Color.white);
                material.SetFloat("_Smoothness", 0.2f);
                EditorUtility.SetDirty(material);
                foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                    renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "Illegal Boat Red Marker";
                marker.transform.SetParent(root.transform, false);
                marker.transform.localPosition = new Vector3(0, BoundsOf(model).max.y + 1.2f, 0);
                marker.transform.localScale = new Vector3(1.4f, 0.15f, 1.4f);
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<Collider>());
                var red = SaveMaterial("Illegal Boat Marker", Shader.Find("Universal Render Pipeline/Unlit"));
                red.SetColor("_BaseColor", new Color(1, 0.12f, 0.08f));
                EditorUtility.SetDirty(red);
                marker.GetComponent<Renderer>().sharedMaterial = red;
                root.AddComponent<IllegalFishingBoat>();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static Material SaveMaterial(string name, Shader shader)
        {
            if (shader == null) throw new InvalidOperationException("Missing shader for " + name);
            string path = Output + "/" + name.Replace(" ", "") + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            return material;
        }

        private static void ConfigureBoatMaterials(GameObject boat)
        {
            int number = 0;
            foreach (var renderer in boat.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source == null || source.shader == null) continue;
                    var converted = SaveMaterial("Boat " + number++, Shader.Find("Universal Render Pipeline/Lit"));
                    converted.SetColor("_BaseColor", source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white);
                    var texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
                    if (texture == null && source.HasProperty("_MainTex")) texture = source.GetTexture("_MainTex");
                    if (texture == null) texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/Korea/marine_assets_21/boat_lv1/full/boat_lv1_texture.png");
                    converted.SetTexture("_BaseMap", texture);
                    converted.SetFloat("_Smoothness", 0.2f);
                    EditorUtility.SetDirty(converted);
                    slots[i] = converted;
                }
                renderer.sharedMaterials = slots;
            }
        }

        private static ParticleSystem CreateRain(Transform parent)
        {
            var node = new GameObject("Rain", typeof(ParticleSystem));
            node.transform.SetParent(parent, false);
            node.transform.rotation = Quaternion.Euler(90, 0, 0);
            var system = node.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = 1.5f;
            main.startSpeed = 95;
            main.startSize = 1.8f;
            main.startColor = new Color(0.65f, 0.82f, 0.93f, 0.65f);
            main.maxParticles = 4000;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = 1800;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(270, 230, 1);
            var material = SaveMaterial("Rain", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Assets/Korea/Textures/RainStreak.png"));
            material.SetFloat("_Surface", 1);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
            return system;
        }

        private static ParticleSystem CreateHit(Transform parent)
        {
            var node = new GameObject("Northern Hit", typeof(ParticleSystem));
            node.transform.SetParent(parent, false);
            var system = node.GetComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.5f;
            main.startLifetime = 0.7f;
            main.startSpeed = 12;
            main.startSize = 3;
            main.startColor = new Color(1, 0.25f, 0.03f);
            var emission = system.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, 60) });
            system.GetComponent<ParticleSystemRenderer>().sharedMaterial = SaveMaterial("Impact", Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            return system;
        }

        private static void CreateNorthernBoundary(Transform parent, Bounds bounds, float z)
        {
            var node = new GameObject("Northern Danger Boundary", typeof(LineRenderer));
            node.transform.SetParent(parent, false);
            var line = node.GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPositions(new[] { new Vector3(bounds.min.x, 1, z), new Vector3(bounds.max.x, 1, z) });
            line.widthMultiplier = 1.5f;
            var material = SaveMaterial("Northern Boundary", Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(0.95f, 0.12f, 0.1f));
            line.sharedMaterial = material;
        }

        [MenuItem("Tools/Love and Peace/Validate Korea Voyage")]
        public static void ValidateScene()
        {
            var area = UnityEngine.Object.FindAnyObjectByType<KoreaSailingArea>();
            var player = UnityEngine.Object.FindAnyObjectByType<KoreanCoastBoatPlayer>();
            if (area == null || player == null) throw new InvalidOperationException("Voyage scene is not configured.");
            area.Rebuild();
            Vector3 spawn = player.transform.position;
            if (!area.IsSeaPath(spawn, spawn, player.CollisionRadius) || area.IsDangerous(spawn)) throw new InvalidOperationException("Player spawn is not safe sea.");
            if (area.IsSeaPath(new Vector3(area.SailingBounds.min.x, 0, -100), new Vector3(area.SailingBounds.max.x, 0, -100), player.CollisionRadius)) throw new InvalidOperationException("Boat could sweep through land.");
            if (!area.IsDangerous(new Vector3(spawn.x, 0, area.NorthernDangerZ + 1)) || area.IsDangerous(new Vector3(spawn.x, 0, area.NorthernDangerZ - 1))) throw new InvalidOperationException("Northern danger detection failed.");
            Vector3 edge = area.Move(new Vector3(area.SailingBounds.max.x - 10, 0, spawn.z), Vector3.right * 10000, player.CollisionRadius);
            if (edge.x > area.SailingBounds.max.x - player.CollisionRadius + 0.01f) throw new InvalidOperationException("Boat escaped sailing bounds.");
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/KoreaVoyageValidation.txt", "PASS: safe sea spawn, swept land collision, northern danger boundary, outer sailing clamp.\nSpawn: " + spawn + "\nSailing bounds: " + area.SailingBounds);
        }
    }
}
