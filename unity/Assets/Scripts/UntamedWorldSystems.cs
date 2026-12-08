using System.Collections.Generic;
using UnityEngine;

namespace Untamed
{
    // Supplemental world systems for the first UNTAMED prototype.
    // Kept separate from the core controller so each system can be iterated independently.
    public sealed class UntamedWorldSystems : MonoBehaviour
    {
        CharacterController player;
        readonly List<Transform> wildlife = new List<Transform>();
        readonly List<Vector3> wildlifeHomes = new List<Vector3>();
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Light moonSun;
        float dayClock;
        bool craftPanel;
        string notice = "Explore to discover new biomes, ponds and cave entrances.";
        GUIStyle heading, body, action;
        const float CycleLength = 480f;

        void Start()
        {
            player = FindObjectOfType<CharacterController>();
            CreateAtmosphere();
            CreateWorldFeatures();
            CreateWildlife();
        }

        void Update()
        {
            if (player == null) player = FindObjectOfType<CharacterController>();
            dayClock = (dayClock + Time.deltaTime) % CycleLength;
            if (moonSun != null)
            {
                float phase = dayClock / CycleLength;
                float angle = phase * 360f - 90f;
                moonSun.transform.rotation = Quaternion.Euler(angle, 25f, 0);
                moonSun.intensity = Mathf.Lerp(0.18f, 1.15f, Mathf.Clamp01(Mathf.Sin(phase * Mathf.PI)));
                RenderSettings.ambientIntensity = Mathf.Lerp(0.55f, 1.05f, Mathf.Clamp01(Mathf.Sin(phase * Mathf.PI)));
            }
            WanderWildlife();
            if (Input.GetKeyDown(KeyCode.C)) craftPanel = !craftPanel;
        }

        void CreateAtmosphere()
        {
            var sunObject = new GameObject("UNTAMED Day-Night Sun");
            moonSun = sunObject.AddComponent<Light>();
            moonSun.type = LightType.Directional;
            moonSun.intensity = 1.1f;
            moonSun.shadows = LightShadows.Soft;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.40f, .57f, .76f);
            RenderSettings.ambientEquatorColor = new Color(.43f, .45f, .38f);
            RenderSettings.ambientGroundColor = new Color(.16f, .17f, .19f);
            RenderSettings.reflectionIntensity = .8f;
        }

        Material Mat(string key, Color color, float smooth = 0f)
        {
            Material m;
            if (materials.TryGetValue(key, out m)) return m;
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader);
            m.color = color;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            materials[key] = m;
            return m;
        }

        GameObject Cube(string name, Vector3 position, Vector3 scale, Material material, bool collider = true)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(transform, true);
            g.transform.position = position;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) Destroy(g.GetComponent<Collider>());
            return g;
        }

        void CreateWorldFeatures()
        {
            var water = Mat("water", new Color(.10f, .43f, .61f, .78f), .88f);
            var sand = Mat("sand", new Color(.69f, .60f, .39f));
            var moss = Mat("moss", new Color(.20f, .35f, .19f));
            var rock = Mat("cave-rock", new Color(.17f, .19f, .21f));
            var crystal = Mat("crystal", new Color(.23f, .72f, .83f), .75f);
            var trunk = Mat("palm-wood", new Color(.40f, .28f, .16f));
            var canopy = Mat("pine-needles", new Color(.10f, .26f, .20f));

            // Three discoverable feature zones around the starting region.
            for (int i = 0; i < 3; i++)
            {
                int x = (i - 1) * 17;
                int z = 18 + (i % 2) * 13;
                float ground = GroundHeight(x, z);
                Cube("Natural pond bed", new Vector3(x, ground + .06f, z), new Vector3(7, .12f, 7), sand, false);
                var pool = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pool.name = "Shallow water";
                pool.transform.SetParent(transform, true);
                pool.transform.position = new Vector3(x, ground + .20f, z);
                pool.transform.localScale = new Vector3(6.6f, .08f, 6.6f);
                pool.GetComponent<Renderer>().sharedMaterial = water;
                Destroy(pool.GetComponent<Collider>());
                for (int t = 0; t < 5; t++)
                {
                    float a = t * 1.2566f;
                    Vector3 p = new Vector3(x + Mathf.Cos(a) * 4.1f, ground + .55f, z + Mathf.Sin(a) * 4.1f);
                    Cube("Pond mossy bank", p, new Vector3(1.2f, .45f, 1.2f), moss, false);
                }
            }

            // Cave mouths and glowing mineral clusters are placed below the surface.
            for (int i = 0; i < 4; i++)
            {
                int x = -22 + i * 13;
                int z = -16 - (i % 2) * 8;
                float y = GroundHeight(x, z) - 1.3f;
                Cube("Cave roof", new Vector3(x, y + 2.4f, z), new Vector3(7, 1.2f, 6), rock);
                Cube("Cave left wall", new Vector3(x - 3.1f, y, z), new Vector3(.8f, 4, 6), rock);
                Cube("Cave right wall", new Vector3(x + 3.1f, y, z), new Vector3(.8f, 4, 6), rock);
                Cube("Cave back wall", new Vector3(x, y, z + 3), new Vector3(6, 4, .8f), rock);
                for (int c = 0; c < 3; c++)
                    Cube("Luminous cave crystal", new Vector3(x - 1.4f + c * 1.3f, y - .4f, z + 1.2f), new Vector3(.28f, .9f, .28f), crystal, false);
                var glow = new GameObject("Cave crystal glow").AddComponent<Light>();
                glow.transform.SetParent(transform, true);
                glow.transform.position = new Vector3(x, y + .5f, z + 1.4f);
                glow.type = LightType.Point;
                glow.range = 5;
                glow.intensity = .8f;
                glow.color = new Color(.25f, .75f, 1f);
            }

            // Biome markers: dry scrub, temperate forest and cold highland patches.
            for (int i = 0; i < 12; i++)
            {
                int x = (i % 4) * 15 - 23;
                int z = 35 + (i / 4) * 15;
                float y = GroundHeight(x, z);
                if (i < 4)
                {
                    Cube("Dryland sandstone", new Vector3(x, y + .15f, z), new Vector3(2.4f, .3f, 2.4f), sand, false);
                    for (int q = 0; q < 3; q++)
                        Cube("Dryland shrub", new Vector3(x + q - 1, y + .7f, z + .6f), new Vector3(.35f, 1.1f, .35f), trunk, false);
                }
                else if (i < 8)
                {
                    Cube("Forest trunk", new Vector3(x, y + 1.5f, z), new Vector3(.55f, 3, .55f), trunk, false);
                    Cube("Forest canopy", new Vector3(x, y + 3.5f, z), new Vector3(3.1f, 3.1f, 3.1f), canopy, false);
                }
                else
                {
                    Cube("Highland stone", new Vector3(x, y + .8f, z), new Vector3(2.4f, 1.6f, 2.4f), rock, false);
                }
            }
        }

        float GroundHeight(int x, int z)
        {
            float a = Mathf.PerlinNoise((x + 17391) * .035f, (z + 17391) * .035f);
            float b = Mathf.PerlinNoise((x - 17391) * .11f, (z + 17391) * .11f);
            return Mathf.Floor(2 + a * 5 + b * 1.6f) + 1;
        }

        void CreateWildlife()
        {
            var fur = Mat("wildlife-fur", new Color(.56f, .43f, .29f));
            var cream = Mat("wildlife-cream", new Color(.83f, .78f, .63f));
            for (int i = 0; i < 6; i++)
            {
                int x = -12 + i * 5;
                int z = 8 + (i % 3) * 6;
                float y = GroundHeight(x, z);
                var animal = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                animal.name = i % 2 == 0 ? "Wild deer" : "Wild sheep";
                animal.transform.SetParent(transform, true);
                animal.transform.position = new Vector3(x, y + .55f, z);
                animal.transform.localScale = new Vector3(.7f, .7f, .95f);
                animal.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? fur : cream;
                wildlife.Add(animal.transform);
                wildlifeHomes.Add(animal.transform.position);
            }
        }

        void WanderWildlife()
        {
            for (int i = 0; i < wildlife.Count; i++)
            {
                if (wildlife[i] == null) continue;
                Vector3 home = wildlifeHomes[i];
                float phase = Time.time * (.22f + i * .013f) + i * 2.1f;
                Vector3 target = home + new Vector3(Mathf.Sin(phase) * 2.2f, 0, Mathf.Cos(phase * .8f) * 2.2f);
                wildlife[i].position = Vector3.Lerp(wildlife[i].position, target, Time.deltaTime * .35f);
                Vector3 direction = target - wildlife[i].position;
                if (direction.sqrMagnitude > .001f) wildlife[i].rotation = Quaternion.LookRotation(direction);
            }
        }

        void OnGUI()
        {
            if (heading == null)
            {
                heading = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
                body = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, normal = { textColor = Color.white } };
                action = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
            }
            float w = Screen.width;
            GUI.color = new Color(.025f, .045f, .055f, .78f);
            GUI.Box(new Rect(w - 182, 66, 168, 48), GUIContent.none);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(w - 174, 72, 152, 36), "CRAFT  [C]", action)) craftPanel = !craftPanel;
            if (!craftPanel) return;
            GUI.color = new Color(.035f, .055f, .065f, .96f);
            GUI.Box(new Rect(w * .22f, Screen.height * .2f, w * .56f, Screen.height * .58f), GUIContent.none);
            GUI.color = Color.white;
            GUI.Label(new Rect(w * .26f, Screen.height * .24f, w * .48f, 34), "FIELD CRAFTING", heading);
            GUI.Label(new Rect(w * .26f, Screen.height * .32f, w * .48f, 58),
                "Crafting prototypes are available here. Gather wood and stone in the world to unlock better equipment in the next progression pass.", body);
            GUI.Label(new Rect(w * .26f, Screen.height * .45f, w * .48f, 28), "Recipe: 3 wood + 2 stone + 1 fibre", body);
            if (GUI.Button(new Rect(w * .26f, Screen.height * .55f, w * .2f, 48), "CRAFT FIELD KIT", action))
            {
                UntamedGame game = FindObjectOfType<UntamedGame>();
                if (game != null && game.TryCraftFieldKit())
                    notice = "Field kit crafted. Mining reach improved.";
                else
                    notice = "Not enough materials yet. Mine wood, stone and leaves.";
            }
            if (GUI.Button(new Rect(w * .51f, Screen.height * .55f, w * .2f, 48), "CLOSE", action)) craftPanel = false;
            GUI.Label(new Rect(w * .26f, Screen.height * .66f, w * .48f, 36), notice, body);
        }
    }
}