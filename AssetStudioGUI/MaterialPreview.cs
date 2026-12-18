#if NET10_0_OR_GREATER
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Graphics.OpenGL;
using SixLabors.ImageSharp.PixelFormats;
using GLVector = OpenTK.Mathematics.Vector3;

using AssetStudio;
using Matrix4 = OpenTK.Mathematics.Matrix4;
namespace AssetStudioGUI;

partial class AssetStudioGUIForm
{
        private void PreviewModel(ModelConverter model)
        {
            if (model.MeshList.Count > 0)
            {
                viewMatrixData = Matrix4.CreateRotationY(-(float)Math.PI / 4) * Matrix4.CreateRotationX(-(float)Math.PI / 6);
                #region Vertices
                int count = model.MeshList.Sum(m => m.VertexList.Count);
                if (count == 0) { StatusStripUpdate("This model has no vertices."); return; }
                vertexData = new OpenTK.Mathematics.Vector3[count];
                normalData = new OpenTK.Mathematics.Vector3[count];
                int next = 0;
                foreach (var mesh in model.MeshList)
                foreach (var (position, normal) in ModelConverter.WorldVertices(model, mesh))
                {
                    vertexData[next] = new OpenTK.Mathematics.Vector3(position.X, position.Y, position.Z);
                    normalData[next++] = new OpenTK.Mathematics.Vector3(normal.X, normal.Y, normal.Z);
                }
                // Calculate Bounding
                var min = vertexData.Aggregate(OpenTK.Mathematics.Vector3.ComponentMin);
                var max = vertexData.Aggregate(OpenTK.Mathematics.Vector3.ComponentMax);

                // Calculate modelMatrix
                var dist = max - min;
                var offset = (max + min) / 2;
                float d = Math.Max(1e-5f, dist.Length);
                modelMatrixData = Matrix4.CreateTranslation(-offset) * Matrix4.CreateScale(2f / d);
                #endregion
                #region Indicies
                int meshOffset = 0;
                var indices = new List<int>();
                foreach (var mesh in model.MeshList)
                {
                    foreach (var submesh in mesh.SubmeshList)
                    {
                        foreach (var face in submesh.FaceList)
                        {
                            foreach (var index in face.VertexIndices)
                            {
                                int local = checked(submesh.BaseVertex + index);
                                if ((uint)local >= mesh.VertexList.Count) throw new System.IO.InvalidDataException("Invalid mesh index.");
                                indices.Add(checked(local + meshOffset));
                            }
                        }
                    }
                    meshOffset += mesh.VertexList.Count;
                }
                if (indices.Count % 3 != 0) throw new System.IO.InvalidDataException("Incomplete triangle.");
                indiceData = indices.ToArray();
                #endregion
                #region Normals

                // calculate normal by ourself
                normal2Data = new OpenTK.Mathematics.Vector3[vertexData.Length];
                int[] normalCalculatedCount = new int[vertexData.Length];
                Array.Fill(normal2Data, OpenTK.Mathematics.Vector3.Zero);
                Array.Fill(normalCalculatedCount, 0);
                for (int j = 0; j < indiceData.Length; j += 3)
                {
                    var dir1 = vertexData[indiceData[j + 1]] - vertexData[indiceData[j]];
                    var dir2 = vertexData[indiceData[j + 2]] - vertexData[indiceData[j]];
                    var normal = OpenTK.Mathematics.Vector3.Cross(dir1, dir2);
                    if (normal.LengthSquared > 1e-12f) normal.Normalize();
                    for (int k = 0; k < 3; k++)
                    {
                        normal2Data[indiceData[j + k]] += normal;
                        normalCalculatedCount[indiceData[j + k]]++;
                    }
                }
                for (int j = 0; j < vertexData.Length; j++)
                {
                    if (normalCalculatedCount[j] == 0)
                        normal2Data[j] = new OpenTK.Mathematics.Vector3(0, 1, 0);
                    else
                        normal2Data[j] /= normalCalculatedCount[j];
                }
                #endregion
                #region Colors
                colorData = model.MeshList.SelectMany(x => x.VertexList).Select(x => new OpenTK.Mathematics.Vector4(x.Color.R, x.Color.G, x.Color.B, x.Color.A)).ToArray();
                #endregion
                glControl1.Visible = true;
                PreparePreviewMaterials(model);
                CreateVAO();
                StatusStripUpdate("Using OpenGL Version: " + GL.GetString(StringName.Version) + "\n"
                                  + "'Mouse Left'=Rotate | 'Mouse Right'=Move | 'Mouse Wheel'=Zoom \n"
                                  + "'Ctrl W'=Wireframe | 'Ctrl S'=Shade | 'Ctrl N'=ReNormal ");
            }
            else
            {
                StatusStripUpdate("Unable to preview this model");
            }
        }


    private const string vsPreviewShader = @"#version 140

in vec3 vertexPosition;
in vec3 normalDirection;
in vec4 vertexColor;
in vec3 textureUV;
out vec2 uv;
uniform mat4 modelMatrix;
uniform mat4 viewMatrix;
uniform mat4 projMatrix;

out vec3 normal;
out vec4 color;

void main()
{
	gl_Position = projMatrix * viewMatrix * modelMatrix * vec4(vertexPosition, 1.0);
	normal = mat3(viewMatrix) * normalDirection;
	uv = textureUV.xy;
	color = vertexColor; 
}";
    private const string fsPreviewShader = @"#version 140

in vec3 normal;
in vec2 uv;
uniform sampler2D albedo;
uniform vec4 tint;
uniform vec4 uvTransform;
uniform bool textured;

out vec4 outputColor;

void main()
{
	vec3 unitNormal = normalize(normal);
	float nDotProduct = clamp(dot(unitNormal, vec3(0.707, 0, 0.707)), 0, 1);
	vec2 ContributionWeightsSqrt = vec2(0.5, 0.5f) + vec2(0.5f, -0.5f) * unitNormal.y;
	vec2 ContributionWeights = ContributionWeightsSqrt * ContributionWeightsSqrt;

	vec3 color = nDotProduct * vec3(1, 0.957, 0.839) / 3.14159;
	color += vec3(0.779, 0.716, 0.453) * ContributionWeights.y;
	color += vec3(0.368, 0.477, 0.735) * ContributionWeights.x;
	vec4 base = tint;
	if (textured) {
		vec2 coord = uv * uvTransform.xy + uvTransform.zw;
		base *= texture(albedo, vec2(coord.x, 1.0 - coord.y));
		if (base.a < 0.01) discard;
	}
	outputColor = vec4(sqrt(color) * base.rgb, base.a);
}";

    private readonly Dictionary<string, int> previewTextures = new();
    private readonly List<(int Start, int Count, ImportedMaterial Material, ImportedMaterialTexture Map, int Texture)> previewParts = new();
    private GLVector[] previewUV;

    private void ClearPreviewMaterials()
    {
        if (previewTextures.Count > 0)
        {
            glControl1.MakeCurrent();
            foreach (int name in previewTextures.Values) GL.DeleteTexture(name);
            previewTextures.Clear();
        }
        previewParts.Clear();
        previewUV = null;
    }

    private void PreparePreviewMaterials(ModelConverter model)
    {
        ClearPreviewMaterials();
        glControl1.MakeCurrent();
        previewUV = model.MeshList.SelectMany(m => m.VertexList).Select(v =>
            v.UV is { Length: > 0 } && v.UV[0] is { Length: >= 2 } uv ? new GLVector(uv[0], uv[1], 0) : GLVector.Zero).ToArray();
        int start = 0;
        foreach (var mesh in model.MeshList)
        foreach (var part in mesh.SubmeshList)
        {
            var material = model.MaterialList.Find(m => m.Name == part.Material);
            var map = material?.Textures?.FirstOrDefault(t => t.Dest == 0 || t.PropertyName == "_BaseMap");
            int texture = 0;
            if (mesh.hasUV is { Length: > 0 } && mesh.hasUV[0] && map?.Name != null && !previewTextures.TryGetValue(map.Name, out texture))
            {
                var data = model.TextureList.Find(t => t.Name == map.Name)?.Data;
                if (data != null)
                {
                    try
                    {
                        using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(data);
                        var pixels = new byte[checked(image.Width * image.Height * 4)];
                        image.CopyPixelDataTo(pixels);
                        texture = GL.GenTexture();
                        GL.BindTexture(TextureTarget.Texture2D, texture);
                        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
                        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
                        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba, image.Width, image.Height, 0, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
                        previewTextures.Add(map.Name, texture);
                    }
                    catch (Exception ex)
                    {
                        if (texture != 0) GL.DeleteTexture(texture);
                        texture = 0;
                        Logger.Info($"Preview without {map.Name}: {ex.Message}");
                    }
                }
            }
            int count = part.FaceList.Sum(f => f.VertexIndices.Length);
            previewParts.Add((start, count, material, map, texture));
            start += count;
        }
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }

    private static void LinkPreviewProgram(int program)
    {
        // All three programs share a VAO; inactive attributes can otherwise change the assigned slots.
        GL.BindAttribLocation(program, 0, "vertexPosition");
        GL.BindAttribLocation(program, 1, "normalDirection");
        GL.BindAttribLocation(program, 2, "vertexColor");
        GL.BindAttribLocation(program, 3, "textureUV");
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int linked);
        if (linked == 0) throw new InvalidOperationException(GL.GetProgramInfoLog(program));
    }

    private void UsePreviewProgram(int program)
    {
        GL.UseProgram(program);
        GL.UniformMatrix4(GL.GetUniformLocation(program, "modelMatrix"), false, ref modelMatrixData);
        GL.UniformMatrix4(GL.GetUniformLocation(program, "viewMatrix"), false, ref viewMatrixData);
        GL.UniformMatrix4(GL.GetUniformLocation(program, "projMatrix"), false, ref projMatrixData);
    }

    private void DrawPreviewSurface()
    {
        UsePreviewProgram(shadeMode == 1 ? pgmColorID : pgmID);
        GL.PolygonMode(TriangleFace.FrontAndBack, PolygonMode.Fill);
        int tint = GL.GetUniformLocation(pgmID, "tint");
        int textured = GL.GetUniformLocation(pgmID, "textured");
        if (shadeMode == 1 || shadeMode == 2 || previewParts.Count == 0)
        {
            if (shadeMode != 1)
            {
                GL.Uniform4(tint, 1f, 1f, 1f, 1f);
                GL.Uniform1(textured, 0);
            }
            GL.DrawElements(PrimitiveType.Triangles, indiceData.Length, DrawElementsType.UnsignedInt, 0);
            return;
        }
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.Uniform1(GL.GetUniformLocation(pgmID, "albedo"), 0);
        int transform = GL.GetUniformLocation(pgmID, "uvTransform");
        foreach (var part in previewParts)
        {
            var color = part.Material?.Diffuse;
            GL.Uniform4(tint, color?.R ?? 1f, color?.G ?? 1f, color?.B ?? 1f, color?.A ?? 1f);
            GL.Uniform1(textured, part.Texture == 0 ? 0 : 1);
            if (part.Texture != 0)
            {
                GL.BindTexture(TextureTarget.Texture2D, part.Texture);
                GL.Uniform4(transform, part.Map.Scale.X, part.Map.Scale.Y, part.Map.Offset.X, part.Map.Offset.Y);
            }
            GL.DrawElements(PrimitiveType.Triangles, part.Count, DrawElementsType.UnsignedInt, (IntPtr)(part.Start * sizeof(int)));
        }
        GL.BindTexture(TextureTarget.Texture2D, 0);
    }
}
#endif
