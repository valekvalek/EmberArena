using System;
using System.IO;
using UnityEngine;

internal sealed class ArenaModels
{
    internal sealed class Piece
    {
        public Mesh Mesh;
        public Material[] Materials;

        public void AddTo(Transform target)
        {
            target.gameObject.AddComponent<MeshFilter>().sharedMesh = Mesh;
            target.gameObject.AddComponent<MeshRenderer>().sharedMaterials = Materials;
        }
    }

    public readonly Piece[] Ranger;
    public readonly Piece[] Golem;

    public ArenaModels(Func<Color, Material> material)
    {
        Ranger = Read("Ranger", material);
        Golem = Read("Golem", material);
    }

    private static Piece[] Read(string assetName, Func<Color, Material> material)
    {
        TextAsset asset = Resources.Load<TextAsset>(assetName);
        using var buffer = new MemoryStream(asset.bytes);
        using var reader = new BinaryReader(buffer);
        if (reader.ReadUInt32() != 0x31304145) // EA01
            throw new InvalidDataException(assetName);

        var pieces = new Piece[5];
        for (int slot = 0; slot < pieces.Length; slot++)
        {
            int vertexCount = reader.ReadUInt16();
            int materialCount = reader.ReadUInt16();
            if (vertexCount == 0)
                continue;

            var vertices = new Vector3[vertexCount];
            for (int i = 0; i < vertexCount; i++)
                vertices[i] = new Vector3(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()) / 10000f;

            var mesh = new Mesh { name = assetName + " " + slot, vertices = vertices, subMeshCount = materialCount };
            var materials = new Material[materialCount];
            for (int i = 0; i < materialCount; i++)
            {
                materials[i] = material(new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), 255));
                var indices = new int[reader.ReadUInt16()];
                for (int j = 0; j < indices.Length; j++)
                    indices[j] = reader.ReadUInt16();
                mesh.SetTriangles(indices, i, false);
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            pieces[slot] = new Piece { Mesh = mesh, Materials = materials };
        }
        return pieces;
    }

    public void Dispose()
    {
        foreach (Piece piece in Ranger)
            if (piece != null)
                UnityEngine.Object.Destroy(piece.Mesh);
        foreach (Piece piece in Golem)
            if (piece != null)
                UnityEngine.Object.Destroy(piece.Mesh);
    }
}
