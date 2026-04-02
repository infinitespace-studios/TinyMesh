using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using TinyMesh.Core.Mesh;
using TinyMesh.Editor;
using TinyMesh.Editor.Texturing;
using TinyMesh.UI;

namespace TinyMesh.Rendering
{
    // OpenGL ES 3.0 compatibility notes (Raspberry Pi target):
    // - No geometry shaders available; all geometry must be submitted as triangles/lines
    // - Shader profiles vs_3_0/ps_3_0 are used (compatible with GLSL ES 300)
    // - Avoid advanced blend modes not available in ES 3.0
    // TODO: Implement object pooling for MeshBuffers to reduce GC pressure on Pi
    public class MeshRenderer : IDisposable
    {
        /// <summary>
        /// When false, wireframe edge drawing is skipped for performance.
        /// </summary>
        public bool EnableWireframe { get; set; } = true;

        /// <summary>
        /// Controls how the mesh is rendered: Solid (default), Wireframe, or XRay.
        /// </summary>
        public MeshDisplayMode DisplayMode { get; set; } = MeshDisplayMode.Solid;

        /// <summary>Palette texture used for face color sampling.</summary>
        public Texture2D PaletteTexture { get; set; }
        private class MeshBuffers : IDisposable
        {
            public VertexBuffer SolidVB;
            public IndexBuffer SolidIB;
            public VertexBuffer WireVB;
            public int SolidTriangleCount;
            public int WireLineCount;
            public bool IsDirty = true;

            public void Dispose()
            {
                SolidVB?.Dispose();
                SolidIB?.Dispose();
                WireVB?.Dispose();
            }
        }

        private readonly GraphicsDevice _graphicsDevice;
        private readonly Effect _flatShadingEffect;
        private readonly Effect _edgeOutlineEffect;
        private readonly Dictionary<SceneObject, MeshBuffers> _bufferCache = new();

        private static readonly RasterizerState WireRasterizerState = new()
        {
            CullMode = CullMode.None,
            FillMode = FillMode.Solid,
            DepthBias = -0.0001f
        };

        public MeshRenderer(GraphicsDevice graphicsDevice, ContentManager content)
        {
            _graphicsDevice = graphicsDevice;
            _flatShadingEffect = content.Load<Effect>("Effects/FlatShading");
            _edgeOutlineEffect = content.Load<Effect>("Effects/EdgeOutline");
        }

        private void BuildBuffers(SceneObject obj, MeshBuffers buffers)
        {
            var mesh = obj.Mesh;
            if (mesh == null || mesh.Faces.Count == 0)
            {
                buffers.SolidTriangleCount = 0;
                buffers.WireLineCount = 0;
                buffers.IsDirty = false;
                return;
            }

            // --- Solid mesh (flat-shaded triangles via fan triangulation) ---
            var solidVertices = new List<VertexPositionNormalTexture>();
            var solidIndices = new List<short>();

            bool useCornerUVs = mesh.HasPerVertexUVs;
            var faceVerts = new List<Vertex>();
            var faceEdges = new List<HalfEdge>();

            foreach (var face in mesh.Faces)
            {
                var normal = face.Normal;
                int baseIndex = solidVertices.Count;

                if (useCornerUVs)
                {
                    faceEdges.Clear();
                    foreach (var he in face.GetEdges())
                        faceEdges.Add(he);
                    if (faceEdges.Count < 3) continue;

                    foreach (var he in faceEdges)
                    {
                        var uv = mesh.GetCornerUV(he);
                        solidVertices.Add(new VertexPositionNormalTexture(he.Origin.Position, normal, uv));
                    }

                    for (int i = 1; i < faceEdges.Count - 1; i++)
                    {
                        solidIndices.Add((short)baseIndex);
                        solidIndices.Add((short)(baseIndex + i));
                        solidIndices.Add((short)(baseIndex + i + 1));
                    }
                }
                else
                {
                    faceVerts.Clear();
                    foreach (var v in face.GetVertices())
                        faceVerts.Add(v);
                    if (faceVerts.Count < 3) continue;

                    var faceUV = mesh.GetFacePaletteUV(face);

                    foreach (var v in faceVerts)
                        solidVertices.Add(new VertexPositionNormalTexture(v.Position, normal, faceUV));

                    for (int i = 1; i < faceVerts.Count - 1; i++)
                    {
                        solidIndices.Add((short)baseIndex);
                        solidIndices.Add((short)(baseIndex + i));
                        solidIndices.Add((short)(baseIndex + i + 1));
                    }
                }
            }

            buffers.SolidVB?.Dispose();
            buffers.SolidIB?.Dispose();

            if (solidVertices.Count > 0 && solidIndices.Count > 0)
            {
                buffers.SolidVB = new VertexBuffer(_graphicsDevice, VertexPositionNormalTexture.VertexDeclaration,
                    solidVertices.Count, BufferUsage.WriteOnly);
                buffers.SolidVB.SetData(solidVertices.ToArray());

                buffers.SolidIB = new IndexBuffer(_graphicsDevice, typeof(short),
                    solidIndices.Count, BufferUsage.WriteOnly);
                buffers.SolidIB.SetData(solidIndices.ToArray());

                buffers.SolidTriangleCount = solidIndices.Count / 3;
            }
            else
            {
                buffers.SolidVB = null;
                buffers.SolidIB = null;
                buffers.SolidTriangleCount = 0;
            }

            // --- Wire edges (unique edge line list) ---
            var wireVertices = new List<VertexPosition>();

            foreach (var he in mesh.HalfEdges)
            {
                if (he.Origin == null) continue;
                var dest = he.Next?.Origin;
                if (dest == null) continue;

                // Only emit each unique edge once: take the half-edge with the smaller Id
                if (he.Twin == null || he.Id < he.Twin.Id)
                {
                    wireVertices.Add(new VertexPosition(he.Origin.Position));
                    wireVertices.Add(new VertexPosition(dest.Position));
                }
            }

            buffers.WireVB?.Dispose();

            if (wireVertices.Count > 0)
            {
                buffers.WireVB = new VertexBuffer(_graphicsDevice, VertexPosition.VertexDeclaration,
                    wireVertices.Count, BufferUsage.WriteOnly);
                buffers.WireVB.SetData(wireVertices.ToArray());
                buffers.WireLineCount = wireVertices.Count / 2;
            }
            else
            {
                buffers.WireVB = null;
                buffers.WireLineCount = 0;
            }

            buffers.IsDirty = false;
        }

        public void DrawScene(Scene scene, Camera camera)
        {
            // Per-frame uniforms — set once, shared by all objects
            var lightDir = Vector3.Normalize(new Vector3(0.4f, 0.7f, 0.5f));
            var viewProjection = camera.View * camera.Projection;

            _flatShadingEffect.Parameters["View"]?.SetValue(camera.View);
            _flatShadingEffect.Parameters["Projection"]?.SetValue(camera.Projection);
            _flatShadingEffect.Parameters["LightDirection"]?.SetValue(lightDir);
            _flatShadingEffect.Parameters["AmbientIntensity"]?.SetValue(0.25f);
            _flatShadingEffect.Parameters["PaletteTexture"]?.SetValue(PaletteTexture);
            _graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;

            bool drawSolid = DisplayMode != MeshDisplayMode.Wireframe;
            bool drawWire = EnableWireframe || DisplayMode == MeshDisplayMode.Wireframe;
            bool isXRay = DisplayMode == MeshDisplayMode.XRay;

            var defaultTint = isXRay ? new Vector4(1, 1, 1, 0.4f) : new Vector4(1, 1, 1, 1);
            _flatShadingEffect.Parameters["TintColor"]?.SetValue(defaultTint);

            // Materialize visible objects once — GetVisibleObjects() is a lazy LINQ query
            var visibleObjects = scene.GetVisibleObjects().ToList();

            // Ensure all buffers are up-to-date before drawing
            foreach (var obj in visibleObjects)
            {
                if (obj.Mesh == null) continue;

                if (!_bufferCache.TryGetValue(obj, out var buffers))
                {
                    buffers = new MeshBuffers();
                    _bufferCache[obj] = buffers;
                }

                if (buffers.IsDirty)
                    BuildBuffers(obj, buffers);
            }

            // --- Batched rendering: group by GPU state to minimize rasterizer switches ---
            // Pass 1: All solid meshes — RasterizerState set once, NoClip technique
            if (drawSolid)
            {
                _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;

                if (isXRay)
                {
                    _graphicsDevice.BlendState = BlendState.AlphaBlend;
                    _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
                }
                else
                {
                    _graphicsDevice.BlendState = BlendState.Opaque;
                    _graphicsDevice.DepthStencilState = DepthStencilState.Default;
                }

                foreach (var obj in visibleObjects)
                {
                    if (obj.Mesh == null) continue;
                    if (!_bufferCache.TryGetValue(obj, out var buffers) || buffers.SolidTriangleCount == 0) continue;

                    _graphicsDevice.SetVertexBuffer(buffers.SolidVB);
                    _graphicsDevice.Indices = buffers.SolidIB;
                    _flatShadingEffect.Parameters["World"]?.SetValue(obj.WorldTransform);

                    var texture = obj.Texture ?? PaletteTexture;
                    _flatShadingEffect.Parameters["PaletteTexture"]?.SetValue(texture);
                    _graphicsDevice.SamplerStates[0] = obj.Texture != null
                        ? SamplerState.LinearWrap
                        : SamplerState.PointClamp;

                    if (obj.MirrorEnabled)
                    {
                        _flatShadingEffect.CurrentTechnique = _flatShadingEffect.Techniques["FlatShaded"];
                        _flatShadingEffect.Parameters["ClipPlane"]?.SetValue(GetMirrorClipPlane(obj.MirrorAxis));
                    }
                    else
                    {
                        _flatShadingEffect.CurrentTechnique = _flatShadingEffect.Techniques["FlatShadedNoClip"];
                    }

                    foreach (var pass in _flatShadingEffect.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, buffers.SolidTriangleCount);
                    }
                }
            }

            // Pass 2: All wireframe edges — RasterizerState set once, NoClip technique
            if (drawWire)
            {
                _graphicsDevice.DepthStencilState = DepthStencilState.Default;
                _graphicsDevice.RasterizerState = WireRasterizerState;
                _graphicsDevice.BlendState = BlendState.Opaque;

                foreach (var obj in visibleObjects)
                {
                    if (obj.Mesh == null) continue;
                    if (!_bufferCache.TryGetValue(obj, out var buffers) || buffers.WireLineCount == 0) continue;

                    _graphicsDevice.SetVertexBuffer(buffers.WireVB);

                    var wvp = obj.WorldTransform * viewProjection;
                    _edgeOutlineEffect.Parameters["WorldViewProjection"].SetValue(wvp);
                    _edgeOutlineEffect.Parameters["World"]?.SetValue(obj.WorldTransform);

                    var edgeColorVec = obj.IsSelected ? Theme.SelectEdge : Theme.MeshEdge;
                    _edgeOutlineEffect.Parameters["LineColor"].SetValue(
                        new Vector4(edgeColorVec.X, edgeColorVec.Y, edgeColorVec.Z, edgeColorVec.W));

                    if (obj.MirrorEnabled)
                    {
                        _edgeOutlineEffect.CurrentTechnique = _edgeOutlineEffect.Techniques["EdgeOutlineDrawing"];
                        _edgeOutlineEffect.Parameters["ClipPlane"]?.SetValue(GetMirrorClipPlane(obj.MirrorAxis));
                    }
                    else
                    {
                        _edgeOutlineEffect.CurrentTechnique = _edgeOutlineEffect.Techniques["EdgeOutlineDrawingNoClip"];
                    }

                    foreach (var pass in _edgeOutlineEffect.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        _graphicsDevice.DrawPrimitives(PrimitiveType.LineList, 0, buffers.WireLineCount);
                    }
                }
            }

            // Pass 3: All mirror solid previews — Clip technique
            if (drawSolid)
            {
                _graphicsDevice.RasterizerState = RasterizerState.CullClockwise;
                _graphicsDevice.BlendState = BlendState.AlphaBlend;
                _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
                _flatShadingEffect.CurrentTechnique = _flatShadingEffect.Techniques["FlatShaded"];

                foreach (var obj in visibleObjects)
                {
                    if (obj.Mesh == null || !obj.MirrorEnabled) continue;
                    if (!_bufferCache.TryGetValue(obj, out var buffers) || buffers.SolidTriangleCount == 0) continue;

                    var mirrorTransform = obj.WorldTransform * GetMirrorScale(obj.MirrorAxis);
                    var mirrorClipPlane = -GetMirrorClipPlane(obj.MirrorAxis);

                    _graphicsDevice.SetVertexBuffer(buffers.SolidVB);
                    _graphicsDevice.Indices = buffers.SolidIB;
                    _flatShadingEffect.Parameters["World"]?.SetValue(mirrorTransform);

                    var mirrorTexture = obj.Texture ?? PaletteTexture;
                    _flatShadingEffect.Parameters["PaletteTexture"]?.SetValue(mirrorTexture);
                    _graphicsDevice.SamplerStates[0] = obj.Texture != null
                        ? SamplerState.LinearWrap
                        : SamplerState.PointClamp;

                    _flatShadingEffect.Parameters["TintColor"]?.SetValue(new Vector4(0.7f, 0.85f, 1.0f, 0.6f));
                    _flatShadingEffect.Parameters["ClipPlane"]?.SetValue(mirrorClipPlane);

                    foreach (var pass in _flatShadingEffect.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, buffers.SolidTriangleCount);
                    }
                }

                _flatShadingEffect.Parameters["TintColor"]?.SetValue(defaultTint);
                _flatShadingEffect.Parameters["PaletteTexture"]?.SetValue(PaletteTexture);
                _graphicsDevice.SamplerStates[0] = SamplerState.PointClamp;
            }

            // Pass 4: All mirror wireframe previews — Clip technique
            if (drawWire)
            {
                _graphicsDevice.DepthStencilState = DepthStencilState.Default;
                _graphicsDevice.RasterizerState = WireRasterizerState;
                _graphicsDevice.BlendState = BlendState.AlphaBlend;
                _edgeOutlineEffect.CurrentTechnique = _edgeOutlineEffect.Techniques["EdgeOutlineDrawing"];

                foreach (var obj in visibleObjects)
                {
                    if (obj.Mesh == null || !obj.MirrorEnabled) continue;
                    if (!_bufferCache.TryGetValue(obj, out var buffers)) continue;
                    if (buffers.SolidTriangleCount == 0 || buffers.WireLineCount == 0) continue;

                    var mirrorTransform = obj.WorldTransform * GetMirrorScale(obj.MirrorAxis);
                    var mirrorClipPlane = -GetMirrorClipPlane(obj.MirrorAxis);

                    _graphicsDevice.SetVertexBuffer(buffers.WireVB);
                    var mirrorWvp = mirrorTransform * viewProjection;
                    _edgeOutlineEffect.Parameters["WorldViewProjection"].SetValue(mirrorWvp);
                    _edgeOutlineEffect.Parameters["World"]?.SetValue(mirrorTransform);
                    _edgeOutlineEffect.Parameters["LineColor"].SetValue(new Vector4(0.5f, 0.7f, 1.0f, 0.5f));
                    _edgeOutlineEffect.Parameters["ClipPlane"]?.SetValue(mirrorClipPlane);

                    foreach (var pass in _edgeOutlineEffect.CurrentTechnique.Passes)
                    {
                        pass.Apply();
                        _graphicsDevice.DrawPrimitives(PrimitiveType.LineList, 0, buffers.WireLineCount);
                    }
                }
            }

            // Restore default state
            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
        }

        private static Vector4 GetMirrorClipPlane(MirrorAxis axis) => axis switch
        {
            MirrorAxis.X => new Vector4(1, 0, 0, 0),
            MirrorAxis.Y => new Vector4(0, 1, 0, 0),
            MirrorAxis.Z => new Vector4(0, 0, 1, 0),
            _ => Vector4.Zero
        };

        private static Matrix GetMirrorScale(MirrorAxis axis) => axis switch
        {
            MirrorAxis.X => Matrix.CreateScale(-1, 1, 1),
            MirrorAxis.Y => Matrix.CreateScale(1, -1, 1),
            MirrorAxis.Z => Matrix.CreateScale(1, 1, -1),
            _ => Matrix.Identity
        };

        public void RebuildBuffers(SceneObject obj)
        {
            if (!_bufferCache.TryGetValue(obj, out var buffers))
            {
                buffers = new MeshBuffers();
                _bufferCache[obj] = buffers;
            }
            BuildBuffers(obj, buffers);
        }

        public void MarkDirty(SceneObject obj)
        {
            if (_bufferCache.TryGetValue(obj, out var buffers))
                buffers.IsDirty = true;
        }

        /// <summary>
        /// Marks a specific scene object's buffers as dirty so they are rebuilt on next draw.
        /// </summary>
        public void InvalidateObject(SceneObject obj)
        {
            MarkDirty(obj);
        }

        public void Dispose()
        {
            foreach (var buffers in _bufferCache.Values)
                buffers.Dispose();
            _bufferCache.Clear();
        }
    }
}
