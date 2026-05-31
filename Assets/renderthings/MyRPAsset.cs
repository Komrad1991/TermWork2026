using UnityEngine;
using UnityEngine.Rendering;

[CreateAssetMenu(menuName = "Rendering/My RP")]

class RPAsset : RenderPipelineAsset<MyRPInstance>
{
    [SerializeField] private Material _defaultMaterial;
    [SerializeField] private Shader _lightShader;
    [SerializeField] private Shader _pixelUpscaleShader;
    [SerializeField, Min(1)] private int _pixelScale = 4;
    [SerializeField, Min(1)] private int _pixelsPerUnit = 16;
    [SerializeField] private bool _debugColoredShadows = false;

    public override Material defaultMaterial => _defaultMaterial;
    public Shader LightShader => _lightShader;
    public Shader PixelUpscaleShader => _pixelUpscaleShader;
    public int PixelScale => _pixelScale;
    public int PixelsPerUnit => _pixelsPerUnit;
    public bool DebugColoredShadows => _debugColoredShadows;

    protected override RenderPipeline CreatePipeline()
    {
        return new MyRPInstance(
            _defaultMaterial,
            _lightShader,
            _pixelUpscaleShader,
            _pixelScale,
            _pixelsPerUnit,
            _debugColoredShadows
        );
    }
}
