// Editor-only importer for the SAME .glb files the three.js build loads (copied byte for byte into Art/Models).
// Unity has no native glTF import and the project adds no package for it: these GLBs are one mesh per file, float attributes,
// uint32 indices, no node transform, no textures (verified), so a ~100 line reader is enough. Output = one Mesh (main object).
//  - Coordinates: three.js shows gameplay (x, y, z) at (x, y, -z), so a vertex of the file maps to Unity as (x, y, -z);
//    triangle winding is flipped to keep the faces outward. Normals get the same z flip.
//  - COLOR_0 -> Mesh.colors (linear, as stored); a file without COLOR_0 gets white colours and the name suffix ":nocolor".
//  - TEXCOORD_0 -> uv with v = 1 - v (glTF has the origin at the top).
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace StoneGrass.EditorTools
{
    [ScriptedImporter(2, "glb")]
    public sealed class GlbImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            byte[] b = File.ReadAllBytes(ctx.assetPath);
            if (b.Length < 20 || BitConverter.ToUInt32(b, 0) != 0x46546C67) throw new Exception("not a GLB: " + ctx.assetPath);
            int jlen = (int)BitConverter.ToUInt32(b, 12);
            var json = MiniJson.Obj(MiniJson.Parse(System.Text.Encoding.UTF8.GetString(b, 20, jlen)));
            int binStart = 20 + jlen + 8;                       // after the BIN chunk header
            var views = MiniJson.Arr(json["bufferViews"]); var accessors = MiniJson.Arr(json["accessors"]);
            var prim = MiniJson.Obj(MiniJson.Arr(MiniJson.Obj(MiniJson.Arr(json["meshes"])[0])["primitives"])[0]);
            var attrs = MiniJson.Obj(prim["attributes"]);

            Func<object, float[]> read = idxObj =>
            {
                var acc = MiniJson.Obj(accessors[(int)(double)idxObj]); var view = MiniJson.Obj(views[(int)MiniJson.Num(acc, "bufferView")]);
                int count = (int)MiniJson.Num(acc, "count"), comp = ComponentsOf(MiniJson.Str(acc, "type"));
                if ((int)MiniJson.Num(acc, "componentType") != 5126) throw new Exception("only float attributes are supported");
                int off = binStart + (int)MiniJson.Num(view, "byteOffset") + (int)MiniJson.Num(acc, "byteOffset");
                int stride = (int)MiniJson.Num(view, "byteStride", comp * 4);
                var r = new float[count * comp];
                for (int i = 0; i < count; i++) for (int k = 0; k < comp; k++) r[i * comp + k] = BitConverter.ToSingle(b, off + i * stride + k * 4);
                return r;
            };

            float[] pos = read(attrs["POSITION"]); int n = pos.Length / 3;
            var verts = new Vector3[n]; for (int i = 0; i < n; i++) verts[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], -pos[i * 3 + 2]);
            var normals = new Vector3[n];
            if (attrs.ContainsKey("NORMAL")) { float[] nr = read(attrs["NORMAL"]); for (int i = 0; i < n; i++) normals[i] = new Vector3(nr[i * 3], nr[i * 3 + 1], -nr[i * 3 + 2]); }
            else for (int i = 0; i < n; i++) normals[i] = Vector3.up;
            var uvs = new Vector2[n];
            if (attrs.ContainsKey("TEXCOORD_0")) { float[] uv = read(attrs["TEXCOORD_0"]); for (int i = 0; i < n; i++) uvs[i] = new Vector2(uv[i * 2], 1f - uv[i * 2 + 1]); }
            bool hasColor = attrs.ContainsKey("COLOR_0");
            var cols = new Color[n];
            if (hasColor) { float[] c = read(attrs["COLOR_0"]); int cc = c.Length / n; for (int i = 0; i < n; i++) cols[i] = new Color(c[i * cc], c[i * cc + 1], c[i * cc + 2], cc > 3 ? c[i * cc + 3] : 1f); }
            else for (int i = 0; i < n; i++) cols[i] = Color.white;

            // indices (uint32 or uint16), winding flipped by the z mirror
            var iacc = MiniJson.Obj(accessors[(int)(double)prim["indices"]]); var iview = MiniJson.Obj(views[(int)MiniJson.Num(iacc, "bufferView")]);
            int icount = (int)MiniJson.Num(iacc, "count"), ictype = (int)MiniJson.Num(iacc, "componentType");
            int ioff = binStart + (int)MiniJson.Num(iview, "byteOffset") + (int)MiniJson.Num(iacc, "byteOffset");
            var tris = new int[icount];
            for (int i = 0; i < icount; i++) tris[i] = ictype == 5125 ? (int)BitConverter.ToUInt32(b, ioff + i * 4) : BitConverter.ToUInt16(b, ioff + i * 2);
            for (int i = 0; i + 2 < icount; i += 3) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }

            var mesh = new Mesh { name = Path.GetFileNameWithoutExtension(ctx.assetPath) + (hasColor ? "" : ":nocolor") };
            mesh.indexFormat = n > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts; mesh.normals = normals; mesh.uv = uvs; mesh.colors = cols; mesh.triangles = tris;
            mesh.RecalculateBounds();
            ctx.AddObjectToAsset("mesh", mesh); ctx.SetMainObject(mesh);
        }

        private static int ComponentsOf(string type)
        {
            switch (type) { case "SCALAR": return 1; case "VEC2": return 2; case "VEC3": return 3; case "VEC4": return 4; }
            throw new Exception("unsupported accessor type " + type);
        }
    }
}
