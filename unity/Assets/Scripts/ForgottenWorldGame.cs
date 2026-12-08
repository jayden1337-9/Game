using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Untamed
{
    public sealed class UntamedGame : MonoBehaviour
    {
        const int ChunkSize = 8;
        const int LoadRadius = 1;
        const float Reach = 6f;
        static readonly Color Grass = new Color(0.24f, 0.43f, 0.20f);
        static readonly Color Dirt = new Color(0.34f, 0.23f, 0.15f);
        static readonly Color Stone = new Color(0.39f, 0.41f, 0.43f);
        static readonly Color Wood = new Color(0.34f, 0.22f, 0.12f);
        static readonly Color Leaves = new Color(0.16f, 0.34f, 0.17f);

        sealed class SaveData { public float x, y, z; public int wood, stone, dirtCount, fiber; public List<BlockSave> removed = new List<BlockSave>(); public List<BlockSave> placed = new List<BlockSave>(); }
        [Serializable] sealed class BlockSave { public int x, y, z; public string kind; }
        sealed class BlockInfo { public GameObject go; public string kind; }

        readonly Dictionary<Vector3Int, BlockInfo> blocks = new Dictionary<Vector3Int, BlockInfo>();
        readonly Dictionary<string, Material> materialCache = new Dictionary<string, Material>();
        readonly HashSet<Vector2Int> loadedChunks = new HashSet<Vector2Int>();
        readonly HashSet<Vector3Int> removedBlocks = new HashSet<Vector3Int>();
        readonly Dictionary<Vector3Int, string> placedBlocks = new Dictionary<Vector3Int, string>();
        CharacterController controller;
        Transform player, cameraPivot;
        Camera playerCamera;
        Light sun;
        Vector3 velocity;
        float yaw, pitch = 12f, lookTouchX, lookTouchY;
        bool inventoryOpen;
        string message = "Welcome to the wild. Explore, mine and build.";
        int seed = 17391;
        float autosave;
        GUIStyle title, label, button;
        string savePath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void StartGame()
        {
            if (FindObjectOfType<UntamedGame>() == null)
            {
                var runtime = new GameObject("UNTAMED Runtime");
                runtime.AddComponent<UntamedGame>();
                runtime.AddComponent<UntamedWorldSystems>();
            }
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            savePath = Path.Combine(Application.persistentDataPath, "untamed-world.json");
            LoadSave();
            BuildLighting();
            BuildPlayer();
            UpdateChunks(true);
            BuildUIStyles();
        }

        void BuildLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.48f, 0.60f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.48f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.16f);
            var lightObject = new GameObject("Sun");
            sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.62f, 0.70f, 0.72f);
            RenderSettings.fogDensity = 0.006f;
        }

        void BuildPlayer()
        {
            var playerObject = new GameObject("Player");
            player = playerObject.transform;
            player.position = new Vector3(0, 12, 0);
            controller = playerObject.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.34f;
            controller.center = new Vector3(0, 0.9f, 0);
            controller.stepOffset = 0.35f;
            var pivot = new GameObject("Camera Pivot");
            cameraPivot = pivot.transform;
            cameraPivot.SetParent(player);
            cameraPivot.localPosition = new Vector3(0, 1.58f, 0);
            var cameraObject = new GameObject("Player Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(cameraPivot);
            cameraObject.transform.localPosition = Vector3.zero;
            playerCamera = cameraObject.AddComponent<Camera>();
            playerCamera.fieldOfView = 76f;
            playerCamera.nearClipPlane = 0.05f;
            playerCamera.farClipPlane = 180f;
            playerCamera.backgroundColor = new Color(0.48f, 0.66f, 0.80f);
        }

        void Update()
        {
            if (player == null) return;
            HandleLook();
            HandleMovement();
            UpdateChunks(false);
            if (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0)) Mine();
            if (Input.GetKeyDown(KeyCode.Q) || Input.GetMouseButtonDown(1)) Place();
            if (Input.GetKeyDown(KeyCode.I)) inventoryOpen = !inventoryOpen;
            if (Input.GetKeyDown(KeyCode.Escape)) inventoryOpen = false;
            autosave += Time.deltaTime;
            if (autosave > 25f) { autosave = 0f; SaveWorld(); }
        }

        void HandleLook()
        {
            float dx = 0, dy = 0;
            if (Input.GetMouseButton(1))
            {
                dx = Input.GetAxis("Mouse X") * 3f;
                dy = Input.GetAxis("Mouse Y") * 3f;
            }
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.position.x > Screen.width * 0.38f && t.position.y > Screen.height * 0.22f)
                {
                    if (t.phase == TouchPhase.Moved) { dx += t.deltaPosition.x * 0.12f; dy += t.deltaPosition.y * 0.12f; }
                }
            }
            yaw += dx;
            pitch = Mathf.Clamp(pitch - dy, -75f, 75f);
            player.rotation = Quaternion.Euler(0, yaw, 0);
            cameraPivot.localRotation = Quaternion.Euler(pitch, 0, 0);
        }

        void HandleMovement()
        {
            float horizontal = 0;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) || Held(new Rect(16, Screen.height - 150, 90, 110))) horizontal -= 1;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || Held(new Rect(112, Screen.height - 150, 90, 110))) horizontal += 1;
            float forward = 0;
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) forward += 1;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) forward -= 1;
            Vector3 move = player.right * horizontal + player.forward * forward;
            if (move.sqrMagnitude > 1) move.Normalize();
            if (controller.isGrounded && velocity.y < 0) velocity.y = -2f;
            if ((Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.UpArrow) || Tap(new Rect(Screen.width - 118, Screen.height - 155, 100, 100))) && controller.isGrounded)
                velocity.y = 7.2f;
            velocity.y += Physics.gravity.y * 1.65f * Time.deltaTime;
            controller.Move((move * 5.4f + Vector3.up * velocity.y) * Time.deltaTime);
            if (player.position.y < -20) { player.position = new Vector3(0, 14, 0); velocity = Vector3.zero; }
        }

        bool Held(Rect topRect)
        {
            Vector2 mouse = Input.mousePosition;
            mouse.y = Screen.height - mouse.y;
            if (Input.GetMouseButton(0) && topRect.Contains(mouse)) return true;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Vector2 p = Input.GetTouch(i).position; p.y = Screen.height - p.y;
                if (topRect.Contains(p)) return true;
            }
            return false;
        }

        bool Tap(Rect topRect)
        {
            if (Input.GetMouseButtonDown(0))
            {
                Vector2 p = Input.mousePosition; p.y = Screen.height - p.y;
                if (topRect.Contains(p)) return true;
            }
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                Vector2 p = t.position; p.y = Screen.height - p.y;
                if (t.phase == TouchPhase.Began && topRect.Contains(p)) return true;
            }
            return false;
        }

        Vector2Int ChunkAt(Vector3 position)
        {
            return new Vector2Int(Mathf.FloorToInt(position.x / ChunkSize), Mathf.FloorToInt(position.z / ChunkSize));
        }

        void UpdateChunks(bool force)
        {
            Vector2Int center = ChunkAt(player.position);
            for (int x = -LoadRadius; x <= LoadRadius; x++)
                for (int z = -LoadRadius; z <= LoadRadius; z++)
                {
                    Vector2Int c = new Vector2Int(center.x + x, center.y + z);
                    if (!loadedChunks.Contains(c)) GenerateChunk(c);
                }
            if (force) return;
            var unload = new List<Vector2Int>();
            foreach (var c in loadedChunks)
                if (Mathf.Abs(c.x - center.x) > LoadRadius || Mathf.Abs(c.y - center.y) > LoadRadius) unload.Add(c);
            foreach (var c in unload) UnloadChunk(c);
        }

        int HeightAt(int x, int z)
        {
            float a = Mathf.PerlinNoise((x + seed) * 0.035f, (z + seed) * 0.035f);
            float b = Mathf.PerlinNoise((x - seed) * 0.11f, (z + seed) * 0.11f);
            return Mathf.FloorToInt(2 + a * 5 + b * 1.6f);
        }

        void GenerateChunk(Vector2Int chunk)
        {
            loadedChunks.Add(chunk);
            int startX = chunk.x * ChunkSize, startZ = chunk.y * ChunkSize;
            for (int x = startX; x < startX + ChunkSize; x++)
                for (int z = startZ; z < startZ + ChunkSize; z++)
                {
                    int h = HeightAt(x, z);
                    for (int y = h - 3; y <= h; y++)
                    {
                        Vector3Int p = new Vector3Int(x, y, z);
                        if (removedBlocks.Contains(p)) continue;
                        string kind = y == h ? "grass" : y >= h - 2 ? "dirt" : "stone";
                        AddBlock(p, kind);
                    }
                    int treeHash = Mathf.Abs((x * 73856093) ^ (z * 19349663) ^ seed);
                    if (treeHash % 31 == 0 && h > 3) GenerateTree(x, h + 1, z);
                }
            foreach (var entry in placedBlocks)
                if (entry.Key.x >= startX && entry.Key.x < startX + ChunkSize && entry.Key.z >= startZ && entry.Key.z < startZ + ChunkSize)
                    if (!blocks.ContainsKey(entry.Key)) AddBlock(entry.Key, entry.Value);
        }

        void GenerateTree(int x, int y, int z)
        {
            for (int i = 0; i < 4; i++) AddBlock(new Vector3Int(x, y + i, z), "wood");
            for (int dy = 2; dy <= 5; dy++)
                for (int dx = -2; dx <= 2; dx++)
                    for (int dz = -2; dz <= 2; dz++)
                        if (Mathf.Abs(dx) + Mathf.Abs(dz) + Mathf.Abs(dy - 3) < 5)
                        {
                            Vector3Int p = new Vector3Int(x + dx, y + dy, z + dz);
                            if (!blocks.ContainsKey(p)) AddBlock(p, "leaves");
                        }
        }

        void AddBlock(Vector3Int position, string kind)
        {
            if (blocks.ContainsKey(position)) return;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = kind;
            go.transform.position = position;
            go.transform.SetParent(transform, true);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = MakeMaterial(ColorFor(kind));
            blocks[position] = new BlockInfo { go = go, kind = kind };
        }

        Material MakeMaterial(Color color)
        {
            string key = ColorUtility.ToHtmlStringRGBA(color);
            Material cached;
            if (materialCache.TryGetValue(key, out cached)) return cached;
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader);
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
            texture.name = "UNTAMED procedural block texture";
            texture.wrapMode = TextureWrapMode.Repeat;
            texture.filterMode = FilterMode.Point;
            var random = new System.Random(key.GetHashCode());
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    float shade = 0.82f + (float)random.NextDouble() * 0.34f;
                    texture.SetPixel(x, y, new Color(
                        Mathf.Clamp01(color.r * shade),
                        Mathf.Clamp01(color.g * shade),
                        Mathf.Clamp01(color.b * shade), 1f));
                }
            texture.Apply(false, true);
            material.mainTexture = texture;
            material.color = Color.white;
            materialCache[key] = material;
            return material;
        }

        Color ColorFor(string kind)
        {
            switch (kind)
            {
                case "grass": return Grass;
                case "dirt": return Dirt;
                case "stone": return Stone;
                case "wood": return Wood;
                case "leaves": return Leaves;
                default: return new Color(0.55f, 0.48f, 0.30f);
            }
        }

        void UnloadChunk(Vector2Int chunk)
        {
            int sx = chunk.x * ChunkSize, sz = chunk.y * ChunkSize;
            var remove = new List<Vector3Int>();
            foreach (var entry in blocks)
                if (entry.Key.x >= sx && entry.Key.x < sx + ChunkSize && entry.Key.z >= sz && entry.Key.z < sz + ChunkSize)
                    remove.Add(entry.Key);
            foreach (var p in remove)
            {
                Destroy(blocks[p].go);
                blocks.Remove(p);
            }
            loadedChunks.Remove(chunk);
        }

        void Mine()
        {
            if (inventoryOpen) return;
            RaycastHit hit;
            if (Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward, out hit, Reach + toolKits * 0.35f))
            {
                Vector3Int p = Vector3Int.RoundToInt(hit.collider.transform.position);
                BlockInfo info;
                if (blocks.TryGetValue(p, out info))
                {
                    if (info.kind == "grass" || info.kind == "dirt" || info.kind == "stone" || info.kind == "wood" || info.kind == "leaves")
                    {
                        if (info.kind == "wood") wood++;
                        else if (info.kind == "stone") stone++;
                        else if (info.kind == "leaves") fiber++;
                        else dirtCount++;
                        Destroy(info.go);
                        blocks.Remove(p);
                        removedBlocks.Add(p);
                        placedBlocks.Remove(p);
                        message = "Mined " + info.kind + ".";
                    }
                }
            }
        }

        void Place()
        {
            if (inventoryOpen) return;
            RaycastHit hit;
            if (!Physics.Raycast(playerCamera.transform.position, playerCamera.transform.forward, out hit, Reach)) return;
            Vector3Int target = Vector3Int.RoundToInt(hit.collider.transform.position + hit.normal);
            if (Vector3.Distance(player.position, target + Vector3.one * 0.5f) < 1.7f || blocks.ContainsKey(target)) return;
            string kind = selectedBlock;
            if (kind == "wood" && wood <= 0 || kind == "stone" && stone <= 0 || kind == "dirt" && dirtCount <= 0) { message = "Not enough " + kind + "."; return; }
            if (kind == "wood") wood--; else if (kind == "stone") stone--; else dirtCount--;
            removedBlocks.Remove(target);
            placedBlocks[target] = kind;
            AddBlock(target, kind);
            message = "Placed " + kind + ".";
        }

        int wood, stone, dirtCount, fiber;
        int toolKits;
        string selectedBlock = "wood";

        public bool TryCraftFieldKit()
        {
            if (wood < 3 || stone < 2 || fiber < 1)
            {
                message = "Need 3 wood, 2 stone and 1 fibre to craft a field kit.";
                return false;
            }
            wood -= 3;
            stone -= 2;
            fiber -= 1;
            toolKits++;
            message = "Field kit crafted. Mining reach improved.";
            return true;
        }

        void SaveWorld()
        {
            try
            {
                var data = new SaveData { x = player.position.x, y = player.position.y, z = player.position.z, wood = wood, stone = stone, dirtCount = dirtCount, fiber = fiber };
                foreach (var p in removedBlocks) data.removed.Add(new BlockSave { x = p.x, y = p.y, z = p.z, kind = "removed" });
                foreach (var e in placedBlocks) data.placed.Add(new BlockSave { x = e.Key.x, y = e.Key.y, z = e.Key.z, kind = e.Value });
                File.WriteAllText(savePath, JsonUtility.ToJson(data));
            }
            catch (Exception e) { Debug.LogWarning("World save failed: " + e.Message); }
        }

        void LoadSave()
        {
            if (!File.Exists(savePath)) return;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(savePath));
                if (data == null) return;
                if (data.removed != null) foreach (var b in data.removed) removedBlocks.Add(new Vector3Int(b.x, b.y, b.z));
                if (data.placed != null) foreach (var b in data.placed) placedBlocks[new Vector3Int(b.x, b.y, b.z)] = b.kind;
                wood = data.wood; stone = data.stone; dirtCount = data.dirtCount; fiber = data.fiber;
                savedPosition = new Vector3(data.x, data.y, data.z);
                hasSavedPosition = true;
            }
            catch (Exception e) { Debug.LogWarning("World save could not be loaded: " + e.Message); }
        }

        Vector3 savedPosition;
        bool hasSavedPosition;
        void Start()
        {
            if (hasSavedPosition) player.position = savedPosition;
        }

        void OnApplicationPause(bool pause) { if (pause) SaveWorld(); }
        void OnApplicationQuit() { SaveWorld(); }

        void BuildUIStyles()
        {
            title = new GUIStyle(GUI.skin.label) { fontSize = 23, fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 14, normal = { textColor = Color.white }, wordWrap = true };
            button = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        void OnGUI()
        {
            if (title == null) BuildUIStyles();
            float s = Mathf.Clamp(Screen.width / 900f, 0.75f, 1.35f);
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
            float w = Screen.width / s, h = Screen.height / s;
            GUI.color = new Color(0.04f, 0.06f, 0.05f, 0.78f);
            GUI.Box(new Rect(12, 12, 300, 82), GUIContent.none);
            GUI.color = Color.white;
            GUI.Label(new Rect(24, 16, 270, 34), "UNTAMED", title);
            GUI.Label(new Rect(24, 51, 275, 28), "WOOD " + wood + "   STONE " + stone + "   DIRT " + dirtCount, label);
            GUI.Label(new Rect(20, h - 32, w - 40, 26), message, label);

            GUI.color = new Color(1, 1, 1, 0.82f);
            GUI.Box(new Rect(14, h - 145, 190, 112), GUIContent.none);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(22, h - 136, 78, 96), "◀", button)) { }
            if (GUI.Button(new Rect(112, h - 136, 78, 96), "▶", button)) { }
            if (GUI.Button(new Rect(w - 104, h - 130, 90, 90), "JUMP", button)) { if (controller.isGrounded) velocity.y = 7.2f; }
            if (GUI.Button(new Rect(w - 210, h - 78, 88, 48), "MINE", button)) Mine();
            if (GUI.Button(new Rect(w - 112, h - 78, 98, 48), "PLACE", button)) Place();
            if (GUI.Button(new Rect(w - 118, 16, 104, 42), inventoryOpen ? "CLOSE" : "BAG", button)) inventoryOpen = !inventoryOpen;

            if (inventoryOpen)
            {
                GUI.color = new Color(0.06f, 0.08f, 0.07f, 0.96f);
                GUI.Box(new Rect(w * 0.24f, h * 0.18f, w * 0.52f, h * 0.56f), GUIContent.none);
                GUI.color = Color.white;
                GUI.Label(new Rect(w * 0.28f, h * 0.21f, 400, 38), "SURVIVOR'S PACK", title);
                GUI.Label(new Rect(w * 0.28f, h * 0.30f, 400, 30), "Wood: " + wood + "   Stone: " + stone + "   Dirt: " + dirtCount + "   Fibre: " + fiber, label);
                GUI.Label(new Rect(w * 0.28f, h * 0.38f, 400, 30), "Choose a block to place:", label);
                if (GUI.Button(new Rect(w * 0.28f, h * 0.46f, 100, 48), "WOOD")) selectedBlock = "wood";
                if (GUI.Button(new Rect(w * 0.40f, h * 0.46f, 100, 48), "STONE")) selectedBlock = "stone";
                if (GUI.Button(new Rect(w * 0.52f, h * 0.46f, 100, 48), "DIRT")) selectedBlock = "dirt";
                GUI.Label(new Rect(w * 0.28f, h * 0.59f, 400, 28), "Selected: " + selectedBlock, label);
                if (GUI.Button(new Rect(w * 0.28f, h * 0.66f, 120, 42), "SAVE WORLD")) { SaveWorld(); message = "World saved."; }
            }
            GUI.matrix = old;
            GUI.color = Color.white;
        }
    }
}
