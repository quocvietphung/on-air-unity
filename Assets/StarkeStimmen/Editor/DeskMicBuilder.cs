using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarkeStimmen.EditorTools
{
    /// <summary>
    /// A desk podcast microphone (wire-mesh head, body with two knobs and a status light, U-shaped yoke, round foot),
    /// built from primitives and parented to the camera. It sits just below the picture and rises into view while the
    /// player records an answer, like a real microphone right in front of the screen.
    /// </summary>
    public static class DeskMicBuilder
    {
        const string MatDir = "Assets/StarkeStimmen/Materials";
        const string GrillePath = "Assets/StarkeStimmen/Materials/MicGrille.png";

        public struct Result
        {
            public Transform Root;
            public Renderer Led;
        }

        public static Result Build(Transform camera)
        {
            Material grille = GrilleMaterial();
            Material shell = Metal("MicShell", new Color(0.05f, 0.055f, 0.06f), 0.55f, 0.62f);
            Material knob = Metal("MicKnob", new Color(0.03f, 0.03f, 0.035f), 0.3f, 0.5f);
            Material trim = Metal("MicTrim", new Color(0.16f, 0.17f, 0.18f), 0.8f, 0.75f);
            Material led = MaterialAt("MicLed");
            led.SetColor("_BaseColor", new Color(0.1f, 0.9f, 0.3f));
            led.EnableKeyword("_EMISSION");
            led.SetColor("_EmissionColor", new Color(0.1f, 1f, 0.3f) * 2f);
            EditorUtility.SetDirty(led);

            var root = new GameObject("Desk microphone").transform;
            root.SetParent(camera, false);
            // camera space: centred between the armchairs, standing just above the question panel (the UI plane is 1 m away)
            root.localPosition = new Vector3(0.035f, 0.01f, 0.8f);
            root.localRotation = Quaternion.Euler(-14f, 28f, 0f);

            // foot, stem and yoke
            Shape(root, "Foot", PrimitiveType.Cylinder, new Vector3(0, 0.006f, 0), Quaternion.identity, new Vector3(0.11f, 0.006f, 0.11f), shell);
            Shape(root, "Foot ring", PrimitiveType.Cylinder, new Vector3(0, 0.0135f, 0), Quaternion.identity, new Vector3(0.05f, 0.0015f, 0.05f), trim);
            Shape(root, "Stem", PrimitiveType.Cylinder, new Vector3(0, 0.033f, 0), Quaternion.identity, new Vector3(0.022f, 0.02f, 0.022f), shell);
            Shape(root, "Yoke bar", PrimitiveType.Cube, new Vector3(0, 0.055f, 0), Quaternion.identity, new Vector3(0.088f, 0.008f, 0.016f), shell);
            foreach (float side in new[] { -1f, 1f })
            {
                Shape(root, "Yoke arm", PrimitiveType.Cube, new Vector3(side * 0.04f, 0.0925f, 0), Quaternion.identity, new Vector3(0.008f, 0.083f, 0.016f), shell);
                Shape(root, "Side knob", PrimitiveType.Cylinder, new Vector3(side * 0.05f, 0.128f, 0), Quaternion.Euler(0, 0, 90), new Vector3(0.026f, 0.007f, 0.026f), knob);
            }

            // body, leaning back a little in the yoke
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localPosition = new Vector3(0, 0.128f, 0);
            body.localRotation = Quaternion.Euler(8f, 0, 0);
            Shape(body, "Shell", PrimitiveType.Cylinder, new Vector3(0, -0.018f, 0), Quaternion.identity, new Vector3(0.068f, 0.048f, 0.068f), shell);
            Shape(body, "Shell base", PrimitiveType.Sphere, new Vector3(0, -0.066f, 0), Quaternion.identity, new Vector3(0.068f, 0.012f, 0.068f), shell);
            Shape(body, "Head ring", PrimitiveType.Cylinder, new Vector3(0, 0.032f, 0), Quaternion.identity, new Vector3(0.0715f, 0.003f, 0.0715f), trim);
            Shape(body, "Head", PrimitiveType.Cylinder, new Vector3(0, 0.068f, 0), Quaternion.identity, new Vector3(0.067f, 0.034f, 0.067f), grille);
            Shape(body, "Head cap", PrimitiveType.Sphere, new Vector3(0, 0.102f, 0), Quaternion.identity, new Vector3(0.067f, 0.03f, 0.067f), grille);

            // front: gain knob with the status light, headphone knob below
            Quaternion facing = Quaternion.Euler(90, 0, 0);
            Shape(body, "Gain knob", PrimitiveType.Cylinder, new Vector3(0, 0.004f, -0.036f), facing, new Vector3(0.024f, 0.005f, 0.024f), knob);
            Shape(body, "Phones knob", PrimitiveType.Cylinder, new Vector3(0, -0.036f, -0.036f), facing, new Vector3(0.024f, 0.005f, 0.024f), knob);
            Renderer light = Shape(body, "Status light", PrimitiveType.Sphere, new Vector3(-0.005f, 0.001f, -0.0412f), Quaternion.identity, Vector3.one * 0.0035f, led);

            // two small lights that only reach the microphone (the stage is metres away)
            Lamp(root, new Vector3(0.22f, 0.3f, -0.18f), new Color(1f, 0.93f, 0.85f), 0.45f, 0.7f);
            Lamp(root, new Vector3(-0.2f, 0.22f, 0.16f), new Color(0.6f, 0.75f, 1f), 0.5f, 0.55f);
            root.gameObject.SetActive(false);
            return new Result { Root = root, Led = light };
        }

        static Renderer Shape(Transform parent, string name, PrimitiveType type, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        static void Lamp(Transform parent, Vector3 position, Color color, float intensity, float range)
        {
            var light = new GameObject("Mic light").AddComponent<Light>();
            light.transform.SetParent(parent, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        static Material Metal(string name, Color color, float metallic, float smoothness)
        {
            Material m = MaterialAt(name);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Woven wire mesh: two sets of diagonal wires with highlights, drawn once into a tiling texture.</summary>
        static Material GrilleMaterial()
        {
            if (!File.Exists(GrillePath))
            {
                const int size = 256;
                var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                const float period = 16f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float a = Wire((x + y) / period), b = Wire((x - y + size) / period);
                        // the wire on top alternates, which makes it look woven
                        bool aOnTop = ((int)((x + y) / period) + (int)((x - y + size) / period)) % 2 == 0;
                        float top = aOnTop ? a : b, under = aOnTop ? b : a;
                        float v = Mathf.Max(top, under * 0.55f);
                        float shade = Mathf.Lerp(0.015f, 0.42f, v * v);
                        texture.SetPixel(x, y, new Color(shade, shade, shade * 1.04f, 1));
                    }

                texture.Apply();
                File.WriteAllBytes(GrillePath, texture.EncodeToPNG());
                Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(GrillePath);
            }

            Material m = Metal("MicGrille", new Color(0.6f, 0.6f, 0.64f), 0.35f, 0.4f);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(GrillePath));
            m.SetTextureScale("_BaseMap", new Vector2(2, 1));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Brightness across one wire: 1 on its crest, 0 in the gap.</summary>
        static float Wire(float t)
        {
            float f = t - Mathf.Floor(t);
            return Mathf.Clamp01(1f - Mathf.Abs(f - 0.5f) * 3.2f);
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
    }
}
