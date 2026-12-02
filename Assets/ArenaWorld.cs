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
        private float stride;

        public void Place(Vector3 position, Vector3 facing, bool running, float recoil, float dt)
        {
            Root.position = position;
            if (facing.sqrMagnitude > 0.001f)
            {
                Quaternion target = Quaternion.LookRotation(facing);
                Root.rotation = Quaternion.RotateTowards(Root.rotation, target, 1080 * dt);
            }

            stride += dt * 19;
            float swing = running ? Mathf.Sin(stride) * 34 : 0;
            LeftLeg.localRotation = Quaternion.Euler(swing, 0, 0);
            RightLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
            Weapon.localRotation = Quaternion.Euler(-15 - 55 * recoil, 0, -12);
        }
    }

    private readonly Transform root;
    private readonly Camera camera;
    private readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
    private readonly Shader shader;
    private readonly Color stone = new Color32(52, 62, 77, 255);
    private readonly Color bronze = new Color32(185, 125, 68, 255);
    private readonly Color dark = new Color32(33, 39, 49, 255);

    public ArenaWorld(Transform root)
    {
        this.root = root;
        shader = Resources.Load<Shader>("ArenaStone");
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
        Part(floor, PrimitiveType.Cube, new Vector3(0, -0.43f, 0), new Vector3(9, 0.7f, 12.2f), dark);
        for (int row = 0; row < 12; row++)
        for (int col = 0; col < 9; col++)
        {
            float tint = 0.8f + ((row * 17 + col * 7) % 8) * 0.05f;
            Color tile = new Color(stone.r * tint, stone.g * tint, stone.b * tint);
            Part(floor, PrimitiveType.Cube, new Vector3(col - 4, -0.09f, row - 5.5f),
                new Vector3(0.975f, 0.16f, 0.975f), tile);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Part(floor, PrimitiveType.Cube, new Vector3(side * 4.36f, 0.13f, 0),
                new Vector3(0.27f, 0.4f, 12.06f), stone);
            Part(floor, PrimitiveType.Cube, new Vector3(0, 0.13f, side * 5.88f),
                new Vector3(8.65f, 0.4f, 0.27f), stone);
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 corner = new Vector3(side * 4.29f, 0, end * 5.76f);
                Part(floor, PrimitiveType.Cube, corner + Vector3.up * 0.42f,
                    new Vector3(0.55f, 0.85f, 0.55f), dark);
                Part(floor, PrimitiveType.Cylinder, corner + Vector3.up * 0.89f,
                    new Vector3(0.68f, 0.09f, 0.68f), bronze);
                Part(floor, PrimitiveType.Sphere, corner + Vector3.up * 1.1f,
                    new Vector3(0.22f, 0.44f, 0.22f), new Color32(255, 160, 76, 255));
            }
        }

        for (int i = 0; i < 4; i++)
        {
            float angle = i * Mathf.PI / 2;
            Transform mark = Part(floor, PrimitiveType.Cube,
                new Vector3(Mathf.Sin(angle) * 0.9f, 0.005f, Mathf.Cos(angle) * 0.9f),
                new Vector3(0.19f, 0.02f, 0.19f), bronze);
            mark.localRotation = Quaternion.Euler(0, 45, 0);
        }
    }

    public Fighter CreateFighter(int kind, Color color, float scale)
    {
        Transform model = Group(kind < 0 ? "Ranger" : "Sentinel", root, Vector3.zero);
        model.localScale = Vector3.one * scale;
        Color armor = kind < 0 ? new Color32(37, 99, 99, 255) : dark;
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
        if (kind < 0 || kind == 1 || kind == 3)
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
        Color32 key = color;
        if (!materials.TryGetValue(key, out Material material))
        {
            material = new Material(shader) { color = color };
            materials.Add(key, material);
        }
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return partTransform;
    }
}
