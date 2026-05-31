using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

class MyRPInstance : RenderPipeline
{

    private Material _lightMaterial;
    private MaterialPropertyBlock _lightProps;
    private Mesh _quadMesh;
    private Material _defaultMaterial;
    private Material _shadowMaterial;
    private readonly Dictionary<int, Mesh> _shadowMeshesByLight = new();
    private static readonly int ShadowMaskId = Shader.PropertyToID("_ShadowMask");
    private Material _pixelUpscaleMaterial;
    private readonly int _pixelScale;
    private readonly int _pixelsPerUnit;
    private readonly bool _debugColoredShadows;

    private static readonly int CameraColorId = Shader.PropertyToID("_CameraColorTex");
    public MyRPInstance(
        Material defaultMaterial,
        Shader lightShader,
        Shader pixelUpscaleShader,
        int pixelScale,
        int pixelsPerUnit,
        bool debugColoredShadows)
    {
        _defaultMaterial = defaultMaterial;
        _lightMaterial = new Material(lightShader);
        _lightProps = new MaterialPropertyBlock();
        _pixelScale = Mathf.Max(1, pixelScale);
        _pixelsPerUnit = Mathf.Max(1, pixelsPerUnit);
        _debugColoredShadows = debugColoredShadows;
        if (pixelUpscaleShader != null)
            _pixelUpscaleMaterial = new Material(pixelUpscaleShader);

        _quadMesh = new Mesh();
        _quadMesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f)
            };
        _quadMesh.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f)
            };
        _quadMesh.triangles = new[] { 0, 1, 2, 2, 3, 0 };
        _quadMesh.RecalculateBounds();
        _quadMesh.RecalculateNormals();

        var shadowShader = Shader.Find("Custom/Shadow");
        if (shadowShader == null)
            shadowShader = Shader.Find("Unlit/Color");
        _shadowMaterial = new Material(shadowShader);
        _shadowMaterial.SetColor("_ShadowColor", new Color(0f, 0f, 0f, 1f));
        _shadowMaterial.color = new Color(0f, 0f, 0f, 1f);
    }

    private Mesh GetShadowMeshForLight(MyLight2D light)
    {
        int id = light.GetInstanceID();
        if (_shadowMeshesByLight.TryGetValue(id, out var mesh) && mesh != null)
            return mesh;

        mesh = new Mesh
        {
            name = $"ShadowMesh_{id}"
        };
        _shadowMeshesByLight[id] = mesh;
        return mesh;
    }

    protected override void Dispose(bool disposing)
    {
        foreach (var pair in _shadowMeshesByLight)
        {
            if (pair.Value != null)
                Object.DestroyImmediate(pair.Value);
        }
        _shadowMeshesByLight.Clear();

        base.Dispose(disposing);
    }


    protected override void Render(ScriptableRenderContext context, List<Camera> cameras)
    {

        foreach (var camera in cameras)
        {

        #if UNITY_EDITOR
            if (camera.cameraType == CameraType.SceneView)
            {
                ScriptableRenderContext.EmitWorldGeometryForSceneView(camera);
            }
        #endif

            if (!camera.TryGetCullingParameters(out var cullingParameters))
                continue;

            var cullingResults = context.Cull(ref cullingParameters);

            using var cmd = new CommandBuffer
            {
                name = $"Render {camera.name}"
            };

            cmd.SetupCameraProperties(camera);

            int w = Mathf.Max(1, camera.pixelWidth / _pixelScale);
            int h = Mathf.Max(1, camera.pixelHeight / _pixelScale);

            var colorDesc = new RenderTextureDescriptor(w, h)
            {
                colorFormat = RenderTextureFormat.ARGB32,
                depthBufferBits = 24,
                msaaSamples = 1
            };

            cmd.GetTemporaryRT(CameraColorId, colorDesc, FilterMode.Point);
            cmd.SetRenderTarget(CameraColorId);
            cmd.ClearRenderTarget(true, true, camera.backgroundColor);

            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            var opaqueSortingSettings = new SortingSettings(camera)
            {
                criteria = SortingCriteria.CommonOpaque
            };

            var opaqueDrawingSettings =
                new DrawingSettings(new ShaderTagId("SRPDefaultUnlit"), opaqueSortingSettings);

            var opaqueFilteringSettings =
                new FilteringSettings(RenderQueueRange.opaque);

            var opaqueRendererListParams =
                new RendererListParams(cullingResults, opaqueDrawingSettings, opaqueFilteringSettings);

            var opaqueRendererList =
                context.CreateRendererList(ref opaqueRendererListParams);

            cmd.DrawRendererList(opaqueRendererList);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            var transparentSortingSettings = new SortingSettings(camera)
            {
                criteria = SortingCriteria.CommonTransparent
            };

            var transparentDrawingSettings =
                new DrawingSettings(new ShaderTagId("SRPDefaultTransparent"), transparentSortingSettings);

            var transparentFilteringSettings =
                new FilteringSettings(RenderQueueRange.transparent);

            var transparentRendererListParams =
                new RendererListParams(cullingResults, transparentDrawingSettings, transparentFilteringSettings);

            var transparentRendererList =
                context.CreateRendererList(ref transparentRendererListParams);

            cmd.DrawRendererList(transparentRendererList);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            if (_lightMaterial != null)
            {
                var shadowMaskDesc = new RenderTextureDescriptor(w, h)
                {
                    colorFormat = RenderTextureFormat.ARGB32,
                    depthBufferBits = 0,
                    msaaSamples = 1
                };

                cmd.GetTemporaryRT(ShadowMaskId, shadowMaskDesc, FilterMode.Point);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();

                for (int lightIndex = 0; lightIndex < MyLight2D.ActiveLights.Count; lightIndex++)
                {
                    var light = MyLight2D.ActiveLights[lightIndex];
                    if (light == null || !light.isActiveAndEnabled)
                        continue;

                    Color debugEdgeColor = light.Color;
                    debugEdgeColor.a = 1f;
                    Vector2 lightPos = light.transform.position;
                    float lightRadius = light.Radius;
                    var shadowVertices = new List<Vector3>();
                    var shadowTriangles = new List<int>();

                    foreach (var caster in MyShadowCaster2D.ActiveCasters)
                    {
                        if (caster == null || !caster.isActiveAndEnabled)
                            continue;

                        if (caster.PointCount < 2)
                            continue;

                        //float maxInfluence = lightRadius + caster.ShadowLength;
                        //Vector2 casterPos = caster.transform.position;
                        //if ((casterPos - lightPos).sqrMagnitude > maxInfluence * maxInfluence)
                        //    continue;

                        for (int i = 0; i < caster.PointCount; i++)
                        {
                            Vector3 p0 = caster.GetWorldPoint(i);
                            Vector3 p1 = caster.GetWorldPoint((i + 1) % caster.PointCount);

                            Vector2 edge = (Vector2)(p1 - p0);

                            
                            float windingSign = Mathf.Sign(caster.transform.lossyScale.x * caster.transform.lossyScale.y);
                            Vector2 outwardNormal = new Vector2(edge.y, -edge.x) * windingSign;

                            
                            Vector2 edgeMid = ((Vector2)p0 + (Vector2)p1) * 0.5f;
                            Vector2 toLight = lightPos - edgeMid;

                            float dot = Vector2.Dot(outwardNormal, toLight);

                            if (dot >= 0f)
                            {
                                Debug.DrawLine(p0, p1, Color.gray, 0f, false);
                                continue;
                            }

                            Debug.DrawLine(p0, p1, debugEdgeColor, 0f, false);

                            Vector3 p0Far = p0 + (p0 - light.transform.position).normalized * caster.ShadowLength;
                            Vector3 p1Far = p1 + (p1 - light.transform.position).normalized * caster.ShadowLength;

                            int start = shadowVertices.Count;

                            shadowVertices.Add(p0);
                            shadowVertices.Add(p1);
                            shadowVertices.Add(p1Far);
                            shadowVertices.Add(p0Far);

                            shadowTriangles.Add(start + 0);
                            shadowTriangles.Add(start + 1);
                            shadowTriangles.Add(start + 2);

                            shadowTriangles.Add(start + 2);
                            shadowTriangles.Add(start + 3);
                            shadowTriangles.Add(start + 0);
                        }
                    }

                    cmd.SetRenderTarget(ShadowMaskId);
                    cmd.ClearRenderTarget(false, true, Color.white);

                    if (shadowVertices.Count > 0)
                    {
                        var shadowMesh = GetShadowMeshForLight(light);
                        shadowMesh.Clear();
                        shadowMesh.SetVertices(shadowVertices);
                        shadowMesh.SetTriangles(shadowTriangles, 0);
                        shadowMesh.RecalculateBounds();

                        cmd.DrawMesh(shadowMesh, Matrix4x4.identity, _shadowMaterial);
                    }

                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();

                    cmd.SetRenderTarget(CameraColorId);
                    cmd.SetGlobalTexture("_ShadowMask", ShadowMaskId);

                    if (_debugColoredShadows && shadowVertices.Count > 0)
                    {
                        var shadowMesh = GetShadowMeshForLight(light);
                        float hue = Mathf.Repeat(lightIndex * 0.6180339f, 1f);
                        Color debugShadowColor = Color.HSVToRGB(hue, 0.9f, 1f);
                        debugShadowColor.a = 0.5f;
                        _shadowMaterial.SetColor("_ShadowColor", debugShadowColor);
                        cmd.DrawMesh(shadowMesh, Matrix4x4.identity, _shadowMaterial, 0, 1);
                    }

                    Vector3 lp = light.transform.position;
                    float ppu = _pixelsPerUnit;
                    lp.x = Mathf.Round(lp.x * ppu) / ppu;
                    lp.y = Mathf.Round(lp.y * ppu) / ppu;

                    float radius = Mathf.Round(light.Radius * ppu) / ppu;

                    var matrix = Matrix4x4.TRS(
                        lp,
                        Quaternion.identity,
                        new Vector3(radius, radius, 1f)
                    );

                    _lightProps.Clear();
                    _lightProps.SetColor("_LightColor", light.Color * light.Intensity);
                    cmd.DrawMesh(_quadMesh, matrix, _lightMaterial, 0, -1, _lightProps);

                    context.ExecuteCommandBuffer(cmd);
                    cmd.Clear();
                }

                cmd.ReleaseTemporaryRT(ShadowMaskId);
                context.ExecuteCommandBuffer(cmd);
                cmd.Clear();
            }



            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

            // Keep final copy stable in Editor (avoids keyword-space issues with material blit).
            cmd.Blit(CameraColorId, BuiltinRenderTextureType.CameraTarget);

            cmd.ReleaseTemporaryRT(CameraColorId);
            context.ExecuteCommandBuffer(cmd);
            cmd.Clear();

#if UNITY_EDITOR
            if (Handles.ShouldRenderGizmos())
            {
                context.DrawGizmos(camera, GizmoSubset.PreImageEffects);
                context.DrawGizmos(camera, GizmoSubset.PostImageEffects);
            }
#endif

            context.Submit();

        }


           
        
    }
}