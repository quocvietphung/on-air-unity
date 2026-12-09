using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarkeStimmen.Core;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// Builds the live-podcast stage from the Arcane Courtyard art: MPFB2 people (CC0) with the shared CC0 clips, Poly Haven
    /// wood (CC0) for floor and stage, and the rest from Unity primitives. The MC and the player (the guest) stand behind the
    /// desk; the audience stands in three rows in front of the stage. Run from the menu or from the command line.
    /// </summary>
    public static class StudioBuilder
    {
        public const string ScenePath = "Assets/StarkeStimmen/Scenes/PodcastLive.unity";
        const string ControllerPath = "Assets/StarkeStimmen/Animation/Person.controller";
        const string MatDir = "Assets/StarkeStimmen/Materials";
        const string Textures = "Assets/Art/PolyHaven/Textures/";

        [MenuItem("On Air/Build Podcast Stage")]
        public static void Build()
        {
            EnsureFolder(MatDir);
            EnsureFolder("Assets/StarkeStimmen/Animation");
            EnsureFolder("Assets/StarkeStimmen/Scenes");
            if (!AssetDatabase.LoadAllAssetsAtPath(CharacterImport.AnimFile).OfType<AnimationClip>().Any(c => c.name == "Idle")) CharacterImport.ConfigureClips();
            AnimatorController controller = Controller();
            PodcastContent content = PodcastContent.Default();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.7f, 0.72f, 0.8f);
            RenderSettings.ambientEquatorColor = new Color(0.42f, 0.38f, 0.34f);
            RenderSettings.ambientGroundColor = new Color(0.18f, 0.16f, 0.15f);
            RenderSettings.skybox = null;

            Material carpet = Flat("Hall_Carpet", new Color(0.16f, 0.17f, 0.2f), 0.05f);
            Material stageWood = Pbr("Stage_Wood", "medieval_wood", new Vector2(3, 2), new Color(0.32f, 0.27f, 0.25f));
            Material foam = Flat("Acoustic_Foam", new Color(0.07f, 0.07f, 0.08f), 0.02f);
            Material wall = Flat("Hall_Wall", new Color(0.2f, 0.21f, 0.24f), 0.1f);
            Material leather = Flat("Black_Leather", new Color(0.05f, 0.05f, 0.055f), 0.62f);
            Material glass = Flat("Black_Glass", new Color(0.02f, 0.02f, 0.025f), 0.92f);
            Material metal = Flat("Mic_Arm", new Color(0.06f, 0.06f, 0.07f), 0.55f);
            Material silver = Flat("Mic_Silver", new Color(0.72f, 0.73f, 0.75f), 0.8f);
            Material mixer = Flat("Mixer_Body", new Color(0.09f, 0.09f, 0.1f), 0.5f);
            Material seat = Flat("Audience_Chair", new Color(0.24f, 0.26f, 0.3f), 0.3f);
            Material onAir = Flat("On_Air", new Color(0.8f, 0.08f, 0.06f), 0.6f, new Color(2.2f, 0.25f, 0.15f));
            Material ring = Flat("Speaker_Ring", new Color(1f, 0.8f, 0.3f), 0.5f, new Color(1.6f, 1.1f, 0.3f));
            Material[] pads =
            {
                Flat("Pad_Green", new Color(0.3f, 0.9f, 0.4f), 0.4f, new Color(0.5f, 1.6f, 0.6f)),
                Flat("Pad_Pink", new Color(1f, 0.5f, 0.6f), 0.4f, new Color(1.6f, 0.6f, 0.8f)),
                Flat("Pad_Yellow", new Color(1f, 0.85f, 0.4f), 0.4f, new Color(1.6f, 1.3f, 0.5f)),
                Flat("Pad_Blue", new Color(0.5f, 0.6f, 1f), 0.4f, new Color(0.6f, 0.8f, 1.8f)),
            };

            var root = new GameObject("Podcast Hall").transform;
            // hall: carpet, side walls, a raised stage with an acoustic-foam back wall (like a podcast studio set)
            Block(root, "Hall floor", new Vector3(0, -0.05f, -1.5f), new Vector3(16, 0.1f, 18), carpet);
            Block(root, "Left wall", new Vector3(-8, 3, -1.5f), new Vector3(0.3f, 6, 18), wall);
            Block(root, "Right wall", new Vector3(8, 3, -1.5f), new Vector3(0.3f, 6, 18), wall);
            Block(root, "Stage", new Vector3(0, 0.3f, 3.3f), new Vector3(9, 0.6f, 4.4f), stageWood);
            Block(root, "Foam wall base", new Vector3(0, 3.05f, 5.55f), new Vector3(9, 5.3f, 0.12f), foam);
            FoamWall(root, foam, new Vector3(0, 3.05f, 5.48f), 9, 5.1f, 0.85f);
            Block(root, "On air", new Vector3(3.4f, 5.15f, 5.4f), new Vector3(1.3f, 0.42f, 0.06f), onAir);
            Sign(root, "ON AIR", new Vector3(3.4f, 5.15f, 5.36f), 0.03f, Color.white);
            Sign(root, Brand.Show.ToUpperInvariant(), new Vector3(-1.2f, 5.15f, 5.4f), 0.05f, new Color(1f, 0.85f, 0.45f));

            // two black armchairs turned towards each other, a boom-arm mic for each, a low glass table with a mixer
            const float stageTop = 0.6f;
            Vector3 hostSeat = new Vector3(-1.25f, stageTop, 3.2f), guestSeat = new Vector3(1.25f, stageTop, 3.2f);
            const float hostYaw = 118f, guestYaw = 242f;
            Armchair(root, hostSeat, hostYaw, leather);
            Armchair(root, guestSeat, guestYaw, leather);
            BoomMic(root, hostSeat, hostYaw, -1, metal, silver);
            BoomMic(root, guestSeat, guestYaw, 1, metal, silver);
            Block(root, "Coffee table", new Vector3(0, stageTop + 0.2f, 2.55f), new Vector3(1.15f, 0.4f, 0.75f), glass);
            Block(root, "Mixer", new Vector3(0, stageTop + 0.44f, 2.55f), new Vector3(0.48f, 0.06f, 0.34f), mixer);
            Block(root, "Mixer screen", new Vector3(0.1f, stageTop + 0.52f, 2.66f), new Vector3(0.2f, 0.1f, 0.02f), pads[3]);
            for (int i = 0; i < 8; i++)
                Block(root, "Pad", new Vector3(-0.17f + (i % 4) * 0.075f, stageTop + 0.475f, 2.47f + (i / 4) * 0.07f), new Vector3(0.055f, 0.012f, 0.05f), pads[i % pads.Length]);

            Light key = new GameObject("Key light").AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 0.9f;
            key.color = new Color(1f, 0.93f, 0.84f);
            key.shadows = LightShadows.Soft;
            key.transform.rotation = Quaternion.Euler(50, 160, 0);
            Spot(new Vector3(-2.6f, 5.2f, 0.6f), hostSeat + new Vector3(0, 1.1f, 0), new Color(1f, 0.88f, 0.72f), 14f, 40f);
            Spot(new Vector3(2.6f, 5.2f, 0.6f), guestSeat + new Vector3(0, 1.1f, 0), new Color(0.9f, 0.93f, 1f), 14f, 40f);
            Spot(new Vector3(0f, 5.4f, -6.5f), new Vector3(0f, 0.6f, -1.8f), new Color(1f, 0.95f, 0.88f), 16f, 75f);
            Spot(new Vector3(0f, 5.4f, 1.5f), new Vector3(0f, 0.6f, -2.2f), new Color(1f, 0.93f, 0.85f), 14f, 75f);

            var people = new GameObject("People").transform;
            PersonView host = Person(people, content.Host.Id, content.Host.Name, hostSeat, hostYaw, controller, ring);
            PersonView player = Person(people, content.PlayerCharacterId, "Du", guestSeat, guestYaw, controller, ring);
            var audience = new List<PersonView>();
            float[] rows = { -0.4f, -1.9f, -3.4f };
            for (int i = 0; i < content.Audience.Length; i++)
            {
                int row = i / 4, place = i % 4;
                float x = -3f + place * 2f + (row % 2 == 1 ? 0.5f : 0f);
                var at = new Vector3(x, 0, rows[row]);
                AudienceChair(root, at, seat);
                Guest g = content.Audience[i];
                audience.Add(Person(people, g.Id, g.Name, at, 0, controller, ring));
            }

            Transform stageView = View("Stage view", new Vector3(-0.35f, 2.2f, 0.1f), new Vector3(-0.15f, 1.3f, 3.25f));
            Transform menuView = View("Menu view", new Vector3(5.2f, 3.3f, -5.8f), new Vector3(0.6f, 1.3f, 2.8f));
            Transform audienceView = View("Audience view", new Vector3(0f, 2.95f, 4.7f), new Vector3(0f, 0.6f, -2.0f));
            var cameraGo = new GameObject("Main Camera");
            cameraGo.tag = "MainCamera";
            Camera camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.1f, 0.13f);
            camera.fieldOfView = 46;
            camera.nearClipPlane = 0.1f;
            cameraGo.transform.SetPositionAndRotation(menuView.position, menuView.rotation);
            cameraGo.AddComponent<AudioListener>();

            var director = new GameObject("Podcast Director").AddComponent<PodcastDirector>();
            director.host = host;
            director.player = player;
            director.audience = audience.ToArray();
            director.viewCamera = camera;
            director.stageView = stageView;
            director.audienceView = audienceView;
            director.menuView = menuView;
            AddSpeechInput(director.gameObject);
            DeskMicBuilder.Result deskMic = DeskMicBuilder.Build(camera.transform);
            director.deskMic = deskMic.Root;
            director.deskMicLed = deskMic.Led;

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            // the local AI server (Ollama) is plain http on 127.0.0.1
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            AssetDatabase.SaveAssets();
            Debug.Log("[StarkeStimmen] stage built: " + (audience.Count + 2) + " people");
        }

        /// <summary>Offline German speech recognition: whisper.unity with the base q5_1 model in StreamingAssets/Whisper.</summary>
        static void AddSpeechInput(GameObject go)
        {
            var whisper = go.AddComponent<Whisper.WhisperManager>();
            var settings = new SerializedObject(whisper);
            settings.FindProperty("modelPath").stringValue = "Whisper/ggml-base-q5_1.bin";
            settings.FindProperty("isModelPathInStreamingAssets").boolValue = true;
            settings.FindProperty("initOnAwake").boolValue = true;
            settings.FindProperty("useGpu").boolValue = true;
            settings.ApplyModifiedPropertiesWithoutUndo();
            whisper.language = "de";
            whisper.translateToEnglish = false;

            var microphone = go.AddComponent<Whisper.Utils.MicrophoneRecord>();
            microphone.echo = false;
            microphone.useVad = false;
            microphone.loop = false;
            microphone.maxLengthSec = 30;
            microphone.chunksLengthSec = 0.1f;

            var speech = go.AddComponent<SpeechInput>();
            speech.whisper = whisper;
            speech.microphone = microphone;
        }

        static AnimatorController Controller()
        {
            Dictionary<string, AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(CharacterImport.AnimFile).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            AnimatorState idle = State(machine, "Idle", clips, "Idle");
            State(machine, "Talk", clips, "Idle_Neutral");
            AnimatorState wave = State(machine, "Wave", clips, "Wave");
            AnimatorState interact = State(machine, "Interact", clips, "Interact");
            machine.defaultState = idle;
            SitPose.AddLayer(controller);
            foreach (AnimatorState once in new[] { wave, interact })
            {
                AnimatorStateTransition back = once.AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 0.92f;
                back.duration = 0.25f;
            }

            return controller;
        }

        static AnimatorState State(AnimatorStateMachine machine, string name, Dictionary<string, AnimationClip> clips, string clip)
        {
            AnimatorState state = machine.AddState(name);
            if (clips.TryGetValue(clip, out AnimationClip motion)) state.motion = motion;
            else Debug.LogWarning("[StarkeStimmen] clip missing: " + clip);
            return state;
        }

        static PersonView Person(Transform parent, string id, string display, Vector3 position, float yaw, AnimatorController controller, Material ringMaterial)
        {
            string path = File.Exists(CharacterImport.Dir + id + ".fbx") ? CharacterImport.Dir + id + ".fbx" : CharacterImport.Dir + "Villagers/" + id + ".fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject go = model != null ? (GameObject)PrefabUtility.InstantiatePrefab(model, parent) : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            if (model == null) Debug.LogWarning("[StarkeStimmen] character missing: " + path);
            go.name = display + " (" + id + ")";
            go.transform.SetParent(parent, true);
            // Seated: the Sit layer bends the legs, so the standing hip height drops to the seat (see SitPose).
            Quaternion facing = Quaternion.Euler(0, yaw, 0);
            go.transform.SetPositionAndRotation(position + Vector3.up * SitPose.RootDrop - facing * Vector3.forward * 0.05f, facing);
            Animator animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(marker.GetComponent<Collider>());
            marker.name = "Speaker marker";
            marker.transform.SetParent(go.transform, false);
            marker.transform.localPosition = new Vector3(0, -SitPose.RootDrop + 0.015f, 0.25f);
            marker.transform.localScale = new Vector3(0.9f, 0.006f, 0.9f);
            marker.GetComponent<Renderer>().sharedMaterial = ringMaterial;
            marker.SetActive(false);

            var view = go.AddComponent<PersonView>();
            view.personId = id;
            view.displayName = display;
            view.animator = animator;
            view.marker = marker;
            return view;
        }

        static void FoamWall(Transform parent, Material foam, Vector3 centre, float width, float height, float tile)
        {
            var wall = new GameObject("Acoustic foam").transform;
            wall.SetParent(parent, false);
            int cols = Mathf.RoundToInt(width / tile), rows = Mathf.RoundToInt(height / tile);
            for (int c = 0; c < cols; c++)
            for (int r = 0; r < rows; r++)
            {
                Vector3 tileCentre = centre + new Vector3((c + 0.5f) * tile - width / 2, (r + 0.5f) * tile - height / 2, 0);
                bool vertical = (c + r) % 2 == 0;
                for (int k = 0; k < 5; k++)
                {
                    float offset = (k - 2) * tile / 5f;
                    Vector3 p = tileCentre + (vertical ? new Vector3(offset, 0, 0) : new Vector3(0, offset, 0));
                    Vector3 size = vertical ? new Vector3(tile / 5f * 0.55f, tile * 0.96f, 0.07f) : new Vector3(tile * 0.96f, tile / 5f * 0.55f, 0.07f);
                    Block(wall, "Wedge", p, size, foam);
                }
            }
        }

        static void Armchair(Transform parent, Vector3 floor, float yaw, Material leather)
        {
            var chair = new GameObject("Armchair").transform;
            chair.SetParent(parent, false);
            chair.SetPositionAndRotation(floor, Quaternion.Euler(0, yaw, 0));
            Part(chair, new Vector3(0, 0.22f, 0.1f), new Vector3(0.95f, 0.44f, 0.9f), leather);
            Part(chair, new Vector3(0, 0.62f, -0.3f), new Vector3(0.95f, 0.9f, 0.2f), leather);
            Part(chair, new Vector3(-0.52f, 0.36f, 0.08f), new Vector3(0.18f, 0.64f, 0.86f), leather);
            Part(chair, new Vector3(0.52f, 0.36f, 0.08f), new Vector3(0.18f, 0.64f, 0.86f), leather);
        }

        static void AudienceChair(Transform parent, Vector3 floor, Material material)
        {
            var chair = new GameObject("Audience chair").transform;
            chair.SetParent(parent, false);
            chair.position = floor;
            Part(chair, new Vector3(0, 0.42f, 0.1f), new Vector3(0.55f, 0.06f, 0.5f), material);
            Part(chair, new Vector3(0, 0.72f, -0.16f), new Vector3(0.55f, 0.6f, 0.05f), material);
            foreach (float x in new[] { -0.24f, 0.24f })
            foreach (float z in new[] { -0.12f, 0.32f })
                Part(chair, new Vector3(x, 0.2f, z), new Vector3(0.04f, 0.4f, 0.04f), material);
        }

        /// <summary>A boom arm from a pole beside the chair to a mic in front of the seated person's mouth.</summary>
        static void BoomMic(Transform parent, Vector3 seatFloor, float yaw, int side, Material arm, Material silver)
        {
            Quaternion facing = Quaternion.Euler(0, yaw, 0);
            Vector3 right = facing * Vector3.right, forward = facing * Vector3.forward;
            Vector3 mouth = seatFloor + Vector3.up * 1.17f + forward * 0.12f;
            Vector3 mic = mouth + forward * 0.26f;
            Vector3 outward = new Vector3(Mathf.Sign(seatFloor.x), 0, 0);
            Vector3 poleFoot = seatFloor + outward * 0.85f + Vector3.forward * 0.35f;
            Vector3 poleTop = poleFoot + Vector3.up * 1.15f;
            Vector3 elbow = poleTop + Vector3.up * 0.5f + (mic - poleTop) * 0.25f;
            Rod(parent, poleFoot, poleTop, 0.025f, arm);
            Rod(parent, poleTop, elbow, 0.03f, arm);
            Rod(parent, elbow, mic + Vector3.up * 0.12f, 0.03f, arm);
            Rod(parent, mic + Vector3.up * 0.12f, mic, 0.015f, silver);
            Rod(parent, mic - (mic - mouth).normalized * 0.09f, mic + (mic - mouth).normalized * 0.09f, 0.045f, silver);
        }

        static void Rod(Transform parent, Vector3 a, Vector3 b, float radius, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Rod";
            go.transform.SetParent(parent, false);
            go.transform.position = (a + b) / 2;
            go.transform.up = (b - a).normalized;
            go.transform.localScale = new Vector3(radius * 2, Vector3.Distance(a, b) / 2, radius * 2);
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Part(Transform parent, Vector3 local, Vector3 size, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Part";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static Transform View(string name, Vector3 position, Vector3 lookAt)
        {
            var t = new GameObject(name).transform;
            t.position = position;
            t.rotation = Quaternion.LookRotation(lookAt - position);
            return t;
        }

        static void Spot(Vector3 position, Vector3 target, Color color, float intensity = 9f, float angle = 42f)
        {
            Light spot = new GameObject("Spot light").AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.color = color;
            spot.intensity = intensity;
            spot.range = 14;
            spot.spotAngle = angle;
            spot.shadows = LightShadows.Soft;
            spot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        }

        static void Block(Transform parent, string name, Vector3 position, Vector3 scale, Material material, PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        static void Sign(Transform parent, string text, Vector3 position, float size, Color color)
        {
            var go = new GameObject("Sign " + text);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.identity;
            var mesh = go.AddComponent<TextMesh>();
            mesh.text = text;
            mesh.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh.GetComponent<MeshRenderer>().sharedMaterial = mesh.font.material;
            mesh.fontSize = 64;
            mesh.characterSize = size;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.color = color;
        }

        static Material Pbr(string name, string stem, Vector2 tiling, Color tint)
        {
            Material m = MaterialAt(name);
            var diffuse = AssetDatabase.LoadAssetAtPath<Texture2D>(Textures + stem + "/" + stem + "_diff_1k.jpg");
            string normalPath = Textures + stem + "/" + stem + "_nor_gl_1k.jpg";
            var normalImporter = AssetImporter.GetAtPath(normalPath) as TextureImporter;
            if (normalImporter != null && normalImporter.textureType != TextureImporterType.NormalMap)
            {
                normalImporter.textureType = TextureImporterType.NormalMap;
                normalImporter.SaveAndReimport();
            }

            m.SetTexture("_BaseMap", diffuse);
            m.SetTextureScale("_BaseMap", tiling);
            m.SetColor("_BaseColor", tint);
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetTextureScale("_BumpMap", tiling);
                m.EnableKeyword("_NORMALMAP");
            }

            m.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Flat(string name, Color color, float smoothness, Color? emission = null)
        {
            Material m = MaterialAt(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }

            EditorUtility.SetDirty(m);
            return m;
        }

        static Material MaterialAt(string name)
        {
            string path = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
