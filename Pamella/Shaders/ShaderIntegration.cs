/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Text;

using Radiance;
using Radiance.Windows;
using Radiance.Contexts;
using Radiance.Bufferings;
using Radiance.Primitives;
using Radiance.Shaders;
using Radiance.CodeGeneration;
using Radiance.Implementations;

namespace Pamella;

/// <summary>
/// Stores the spatial data of the shader being analyzed.
/// </summary>
static class ShaderScope
{
    [ThreadStatic] public static vec2 Center;
    [ThreadStatic] public static vec2 Size;
    [ThreadStatic] public static vec2 Shift;
    [ThreadStatic] public static val Depth;
    [ThreadStatic] public static bool Placed;
    [ThreadStatic] public static bool Dry;
    [ThreadStatic] public static string Captured;

    /// <summary>
    /// Start the analysis of a shader of a view.
    /// </summary>
    public static void Begin(val x, val y, val width, val height, val depth)
    {
        Center = Radiance.Utils.vec(x, y);
        Size = Radiance.Utils.vec(width, height);
        Depth = depth;
        Shift = null;
        Placed = false;
    }

    public static void End()
    {
        Center = null;
        Size = null;
        Shift = null;
        Depth = null;
        Placed = false;
    }
}

/// <summary>
/// Represents the transformation of the whole screen, applied by place().
/// </summary>
sealed class ScreenDependence : ShaderDependence
{
    public static readonly ScreenDependence Shared = new();

    public static readonly val Zoom = new("pmZoom", ShaderOrigin.Global, [ Shared ]);
    public static readonly val PanX = new("pmPanX", ShaderOrigin.Global, [ Shared ]);
    public static readonly val PanY = new("pmPanY", ShaderOrigin.Global, [ Shared ]);

    public override void AddHeader(StringBuilder sb)
    {
        sb.AppendLine("uniform float pmZoom;");
        sb.AppendLine("uniform float pmPanX;");
        sb.AppendLine("uniform float pmPanY;");
    }

    public override Action AddOperation(IShaderConfiguration ctx)
        => () =>
        {
            ctx.SetFloat("pmZoom", App.Zoom);
            ctx.SetFloat("pmPanX", App.Pan.X);
            ctx.SetFloat("pmPanY", App.Pan.Y);
        };
}

/// <summary>
/// Apply the depth of the draw as the last transformation of a shader.
/// </summary>
sealed class ScopedGenerator(ICodeGenerator inner) : ICodeGenerator
{
    public ShaderPair GenerateShaders(
        vec3 vertObj,
        vec4 fragObj,
        IShaderConfiguration ctx,
        GeneratorOptions options = null,
        boolean visible = null)
        => inner.GenerateShaders(
            ShaderScope.Depth is null ? vertObj : vertObj + Radiance.Utils.vec(0, 0, ShaderScope.Depth),
            fragObj, ctx, options, visible);
}

/// <summary>
/// Add the behaviour of Pamella to the Radiance implementation in use.
/// </summary>
sealed class ScopedFactory(IImplementationFactory inner) : IImplementationFactory
{
    public ShaderContext NewContext()
        => ShaderScope.Dry ? new DryContext() : inner.NewContext();

    public BaseWindow NewWindow()
        => inner.NewWindow();

    public ICodeGenerator NewCodeGenerator()
        => new ScopedGenerator(inner.NewCodeGenerator());
}

/// <summary>
/// A shader context that only captures the generated code.
/// </summary>
sealed class DryContext : ShaderContext
{
    public override void SetFloat(string name, float value) { }
    public override void SetVec(string name, float x, float y) { }
    public override void SetVec(string name, float x, float y, float z) { }
    public override void SetVec(string name, float x, float y, float z, float w) { }
    public override void SetTextureData(string name, Texture texture) { }
    public override void Dispose() { }
    public override void CreateProgram(ShaderPair pair, bool verbose = false)
        => ShaderScope.Captured += pair.VertexShader.Code + "\n" + pair.FragmentShader.Code + "\n";
    public override void Draw(PrimitiveType primitiveType, IBufferedData data) { }
    public override void InitArgs(object[] args) { }
    public override void UseArgs(object[] args) { }
    public override void UseProgram() { }
    public override void SetLineWidth(float width) { }
    public override void SetPointSize(float size) { }
}

/// <summary>
/// Install the extensions of Pamella on Radiance and Blindness.
/// </summary>
static class Integration
{
    static bool installed;

    public static void Install()
    {
        if (installed)
            return;

        installed = true;
        ImplementationConfig.Implementation = new ScopedFactory(ImplementationConfig.Implementation);
        ViewBindings.Install();
    }
}
