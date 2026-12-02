using System.Collections.Generic;
using UnityEngine;

internal sealed class ArenaWorld
{
    internal sealed class Fighter
    {
        public Transform Root;
        public Transform LeftLeg;
        public Transform RightLeg;
        public Transform Weapon;
        public Transform Cape;
        public bool Heavy;
        private float stride;

        public void Place(Vector3 position, Vector3 facing, bool running, float recoil, float dt)
        {
            Root.position = position;
            if (facing.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(facing);
                Root.rotation = Quaternion.RotateTowards(Root.rotation, target, 1080 * dt);
            }

            stride += dt * (Heavy ? 12 : 19);
            float swing = running ? Mathf.Sin(stride) * (Heavy ? 23 : 34) : 0;
            if (running)
                Root.position += Vector3.up * Mathf.Abs(swing) * (Heavy ? 0.0015f : 0.001f);
            LeftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
            RightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
            Weapon.localRotation = Quaternion.Euler(-32 * recoil, 0, 0);
            if (Cape != null)
                Cape.localRotation = Quaternion.Euler(running ? 18 + swing * 0.18f : 0, 0, 0);
        }
    }

    private readonly Transform root;
    private readonly Camera camera;
    private readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
    private readonly Shader shader;
    private readonly ArenaModels models;
    private readonly List<Mesh> courtyardMeshes = new List<Mesh>();
    private readonly Color stone = new Color32(52, 62, 77, 255);
    private readonly Color bronze = new Color32(185, 125, 68, 255);
    private readonly Color dark = new Color32(33, 39, 49, 255);

    public ArenaWorld(Transform root)
    {
        this.root = root;
        shader = Resources.Load<Shader>("ArenaStone");
        models = new ArenaModels(GetMaterial);
        camera = Group("Arena camera", root, new Vector3(0, 11, -7.7f)).gameObject.AddComponent<Camera>();
        camera.transform.rotation = Quaternion.Euler(55, 0, 0);
        camera.orthographic = true;
        camera.orthographicSize = 8.6f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(14, 21, 32, 255);
        camera.depth = 5;

        Light sun = Group("Key light", root, Vector3.zero).gameObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(47, -38, 0);
        sun.intensity = 1.15f;
        sun.color = new Color32(255, 227, 197, 255);
        sun.shadows = LightShadows.Soft;

        Light rim = Group("Rim light", root, Vector3.zero).gameObject.AddComponent<Light>();
        rim.type = LightType.Directional;
        rim.transform.rotation = Quaternion.Euler(26, 150, 0);
        rim.intensity = 0.55f;
        rim.color = new Color32(143, 191, 255, 255);

        BuildCourtyard();
    }

    public void SetViewport(Rect viewport)
    {
        if (viewport.width <= 0 || viewport.height <= 0)
            return;
        camera.rect = new Rect(viewport.x / Screen.width, 1 - viewport.yMax / Screen.height,
            viewport.width / Screen.width, viewport.height / Screen.height);
    }

    public Vector3 Project(Vector3 position) => camera.WorldToScreenPoint(position);

    private void BuildCourtyard()
    {
        Transform floor = Group("Basalt courtyard", root, Vector3.zero);
        var random = new System.Random(218);
        float RandomValue() => (float)random.NextDouble();
        var seeds = new List<Vector2>();
        for (int row = 0; row < 12; row++)
        for (int column = 0; column < 9; column++)
            seeds.Add(new Vector2(column - 4 + (RandomValue() - 0.5f) * 0.72f,
                row - 5.5f + (RandomValue() - 0.5f) * 0.72f));

        var corners = new List<Vector2> { new Vector2(-4.52f, -6.03f), new Vector2(-4.52f, 6.03f),
            new Vector2(4.52f, 6.03f), new Vector2(4.52f, -6.03f) };
        Part(floor, PrimitiveType.Cube, new Vector3(0, -0.26f, 0), new Vector3(9.03f, 0.38f, 12.05f), dark);
        foreach (Vector2 seed in seeds)
        {
            var polygon = new List<Vector2>(corners);
            foreach (Vector2 neighbor in seeds)
            {
                Vector2 normal = neighbor - seed;
                if (normal.sqrMagnitude > 0.001f && normal.sqrMagnitude < 16)
                    polygon = ClipStone(polygon, (seed + neighbor) * 0.5f, normal);
            }
            float tint = 0.9f + RandomValue() * 0.36f;
            AddPaver(floor, polygon, seed, new Color(stone.r * tint, stone.g * tint, stone.b * tint));
        }

        Color moss = new Color32(63, 107, 89, 255);
        Color flame = new Color32(255, 170, 72, 255);
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i < 13; i++)
            {
                float z = i * 0.9f - 5.4f;
                Transform rubble = Part(floor, PrimitiveType.Sphere, new Vector3(side * 4.36f, 0.11f, z),
                    new Vector3(0.5f, 0.35f + RandomValue() * 0.24f, 0.82f + RandomValue() * 0.2f),
                    i % 3 == 0 ? dark : stone);
                rubble.localRotation = Quaternion.Euler(0, RandomValue() * 25, RandomValue() * 16);
                if (i % 3 != 1)
                    Part(floor, PrimitiveType.Sphere, new Vector3(side * 4.11f, 0.10f, z + 0.24f),
                        new Vector3(0.34f, 0.19f, 0.57f), moss);
            }

            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 corner = new Vector3(side * 4.07f, 0, end * 5.52f);
                Part(floor, PrimitiveType.Sphere, corner + Vector3.up * 0.17f,
                    new Vector3(0.92f, 0.39f, 0.87f), dark);
                Part(floor, PrimitiveType.Cylinder, corner + Vector3.up * 0.5f,
                    new Vector3(0.42f, 0.31f, 0.42f), stone);
                Part(floor, PrimitiveType.Sphere, corner + Vector3.up * 0.84f,
                    new Vector3(0.63f, 0.27f, 0.63f), bronze);
                Transform torch = Part(floor, PrimitiveType.Sphere, corner + Vector3.up * 1.04f,
                    new Vector3(0.23f, 0.4f, 0.23f), flame);
                torch.localRotation = Quaternion.Euler(0, 0, -16 * side);
                Light torchLight = Group("Torch light", floor, corner + Vector3.up * 1.26f)
                    .gameObject.AddComponent<Light>();
                torchLight.type = LightType.Point;
                torchLight.color = flame;
                torchLight.range = 2.45f;
                torchLight.intensity = 0.85f;
                Part(floor, PrimitiveType.Sphere, corner + Vector3.up * 0.98f,
                    new Vector3(0.17f, 0.23f, 0.17f), new Color32(255, 224, 138, 255));
            }
        }
    }

    private static List<Vector2> ClipStone(List<Vector2> source, Vector2 midpoint, Vector2 normal)
    {
        var clipped = new List<Vector2>(source.Count + 1);
        for (int i = 0; i < source.Count; i++)
        {
            Vector2 start = source[i];
            Vector2 end = source[(i + 1) % source.Count];
            float a = Vector2.Dot(start - midpoint, normal);
            float b = Vector2.Dot(end - midpoint, normal);
            if (a <= 0)
                clipped.Add(start);
            if ((a < 0 && b > 0) || (a > 0 && b < 0))
                clipped.Add(Vector2.LerpUnclamped(start, end, a / (a - b)));
        }
        return clipped;
    }

    private void AddPaver(Transform floor, List<Vector2> polygon, Vector2 seed, Color color)
    {
        int count = polygon.Count;
        var vertices = new Vector3[count * 2 + 1];
        var indices = new List<int>(count * 9);
        vertices[0] = new Vector3(seed.x, 0, seed.y);
        for (int i = 0; i < count; i++)
        {
            Vector2 top = Vector2.Lerp(seed, polygon[i], 0.91f);
            Vector2 edge = Vector2.Lerp(seed, polygon[i], 0.975f);
            vertices[1 + i] = new Vector3(top.x, 0, top.y);
            vertices[1 + count + i] = new Vector3(edge.x, -0.065f, edge.y);
            int next = (i + 1) % count;
            indices.Add(0);
            indices.Add(1 + i);
            indices.Add(1 + next);
            indices.Add(1 + i);
            indices.Add(1 + count + i);
            indices.Add(1 + next);
            indices.Add(1 + next);
            indices.Add(1 + count + i);
            indices.Add(1 + count + next);
        }
        var mesh = new Mesh { name = "Beveled flagstone", vertices = vertices, triangles = indices.ToArray() };
        mesh.RecalculateNormals();
        courtyardMeshes.Add(mesh);
        var piece = new ArenaModels.Piece { Mesh = mesh, Materials = new[] { GetMaterial(color) } };
        piece.AddTo(Group("Flagstone", floor, Vector3.zero));
    }

    public Fighter CreateFighter(int kind, Color color, float scale)
    {
        Transform model = Group(kind < 0 ? "Ranger" : "Sentinel", root, Vector3.zero);
        model.localScale = Vector3.one * scale;
        if (kind < 0 || kind == 0)
        {
            Fighter sculptedFighter = CreateSculptedFighter(model, kind < 0);
            if (kind < 0)
                TintHero(model, color);
            return sculptedFighter;
        }

        Color armor = dark;
        Part(model, PrimitiveType.Cylinder, new Vector3(0, 0.016f, 0),
            new Vector3(0.61f, 0.009f, 0.61f), dark);

        var fighter = new Fighter { Root = model };
        fighter.LeftLeg = Leg(model, -0.105f, armor);
        fighter.RightLeg = Leg(model, 0.105f, armor);
        Part(model, PrimitiveType.Cube, new Vector3(0, 0.45f, 0),
            new Vector3(0.34f, 0.33f, 0.24f), armor);
        Part(model, PrimitiveType.Cube, new Vector3(0, 0.44f, 0.125f),
            new Vector3(0.26f, 0.21f, 0.06f), color);
        Part(model, PrimitiveType.Sphere, new Vector3(0, 0.7f, 0),
            new Vector3(0.32f, 0.31f, 0.31f), color);
        Part(model, PrimitiveType.Cube, new Vector3(0, 0.68f, 0.13f),
            new Vector3(0.24f, 0.10f, 0.05f), dark);
        for (int side = -1; side <= 1; side += 2)
        {
            Part(model, PrimitiveType.Sphere, new Vector3(side * 0.21f, 0.51f, 0),
                new Vector3(0.18f, 0.15f, 0.2f), color);
            Part(model, PrimitiveType.Cube, new Vector3(side * 0.05f, 0.69f, 0.162f),
                new Vector3(0.044f, 0.025f, 0.016f), new Color32(248, 230, 177, 255));
        }

        fighter.Weapon = Group("Weapon", model, new Vector3(0.23f, 0.46f, 0.065f));
        Part(fighter.Weapon, PrimitiveType.Cube, new Vector3(0, -0.08f, 0.11f),
            new Vector3(0.1f, 0.12f, 0.27f), armor);
        if (kind == 1 || kind == 3)
        {
            Part(fighter.Weapon, PrimitiveType.Cube, new Vector3(0, -0.07f, 0.25f),
                new Vector3(0.07f, 0.07f, 0.25f), bronze);
            Part(fighter.Weapon, PrimitiveType.Cube, new Vector3(0, -0.07f, 0.34f),
                new Vector3(0.32f, 0.052f, 0.052f), color);
        }

        if (kind == 3)
        {
            Part(model, PrimitiveType.Cube, new Vector3(0, 0.84f, 0),
                new Vector3(0.27f, 0.08f, 0.23f), bronze);
            Part(model, PrimitiveType.Cube, new Vector3(-0.15f, 0.88f, 0),
                new Vector3(0.068f, 0.16f, 0.1f), bronze);
            Part(model, PrimitiveType.Cube, new Vector3(0.15f, 0.88f, 0),
                new Vector3(0.068f, 0.16f, 0.1f), bronze);
        }
        return fighter;
    }

    private void TintHero(Transform model, Color color)
    {
        Color32 original = new Color32(49, 162, 153, 255);
        foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>())
        {
            Material[] palette = renderer.sharedMaterials;
            for (int i = 0; i < palette.Length; i++)
                if (((Color32)palette[i].color).Equals(original))
                    palette[i] = GetMaterial(color);
            renderer.sharedMaterials = palette;
        }
    }

    private Fighter CreateSculptedFighter(Transform model, bool hero)
    {
        ArenaModels.Piece[] pieces = hero ? models.Ranger : models.Golem;
        float hipX = hero ? 0.111f : 0.144f;
        float hipHeight = hero ? 0.33f : 0.29f;
        var fighter = new Fighter
        {
            Root = model,
            Heavy = !hero,
            LeftLeg = Group("Left boot", model, new Vector3(-hipX, hipHeight, 0)),
            RightLeg = Group("Right boot", model, new Vector3(hipX, hipHeight, 0)),
            Weapon = Group("Weapon", model, new Vector3(0.105f, 0.425f, 0.16f))
        };
        pieces[0].AddTo(model);
        pieces[1].AddTo(fighter.LeftLeg);
        pieces[2].AddTo(fighter.RightLeg);
        if (hero)
        {
            fighter.Cape = Group("Cape", model, new Vector3(0, 0.67f, -0.09f));
            pieces[3].AddTo(fighter.Weapon);
            pieces[4].AddTo(fighter.Cape);
        }
        return fighter;
    }

    private Transform Leg(Transform parent, float x, Color color)
    {
        Transform pivot = Group("Leg", parent, new Vector3(x, 0.32f, 0));
        Part(pivot, PrimitiveType.Cube, new Vector3(0, -0.135f, 0.025f),
            new Vector3(0.124f, 0.27f, 0.18f), color);
        return pivot;
    }

    public Transform CreateShot(Color color, bool hostile)
    {
        return Part(root, hostile ? PrimitiveType.Sphere : PrimitiveType.Cube, Vector3.zero,
            hostile ? Vector3.one * 0.17f : new Vector3(0.068f, 0.068f, 0.31f), color);
    }

    public void Dispose()
    {
        models.Dispose();
        foreach (Mesh mesh in courtyardMeshes)
            Object.Destroy(mesh);
        foreach (Material material in materials.Values)
            Object.Destroy(material);
    }

    private static Transform Group(string name, Transform parent, Vector3 position)
    {
        Transform group = new GameObject(name).transform;
        group.SetParent(parent, false);
        group.localPosition = position;
        return group;
    }

    private Transform Part(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(shape);
        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
            Object.Destroy(collider);
        }
        Transform partTransform = part.transform;
        partTransform.SetParent(parent, false);
        partTransform.localPosition = position;
        partTransform.localScale = scale;
        part.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial(color);
        return partTransform;
    }

    private Material GetMaterial(Color color)
    {
        Color32 key = color;
        if (!materials.TryGetValue(key, out Material material))
        {
            material = new Material(shader) { color = color };
            if (key.r == 255 && key.g >= 139 && key.b < 150)
                material.SetFloat("_Glow", 0.55f);
            materials.Add(key, material);
        }
        return material;
    }
}
