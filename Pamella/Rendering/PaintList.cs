/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

using Radiance;
using Radiance.Fonts;
using Radiance.Bufferings;

namespace Pamella;

enum PaintOpKind
{
    Draw,
    Clip,
    Offset,
    Child,
    Buffered
}

/// <summary>
/// Represents one step recorded by a Paint function.
/// </summary>
struct PaintOp
{
    public PaintOpKind Kind;
    public ShaderDefinition Shader;
    public Polygon Polygon;
    public float[] Floats;
    public object[] Textures;
    public Area Area;
    public float ShiftX;
    public float ShiftY;
    public bool Corner;
    public TextRun Text;
    public ViewNode Child;
    public BufferedDraw Buffer;

    /// <summary>
    /// Get the shift that place() applies to a text or a canvas draw, relative to the center of the view.
    /// </summary>
    public readonly (float X, float Y) Shift(float width, float height)
    {
        if (Corner)
            return (ShiftX - width / 2, ShiftY - height / 2);

        var (x, y) = Text.Origin(width, height);
        return (x + ShiftX, y + ShiftY);
    }
}

/// <summary>
/// Stores what a view draws, in order. Nothing here touches the GPU.
/// </summary>
sealed class PaintList
{
    [ThreadStatic] public static PaintList Current;

    public List<PaintOp> Ops { get; } = [];

    public void Clear() => Ops.Clear();

    /// <summary>
    /// Record a shader call on the view.
    /// </summary>
    public void AddDraw(ShaderDefinition shader, Polygon polygon, float[] floats, object[] textures)
    {
        (shader, polygon, floats) = shader.Over(polygon, floats);
        Ops.Add(new PaintOp
        {
            Kind = PaintOpKind.Draw,
            Shader = shader,
            Polygon = polygon,
            Floats = floats,
            Textures = textures
        });
    }

    /// <summary>
    /// Record a shader call moved from the corner of the view, used by a canvas.
    /// </summary>
    public void AddDraw(ShaderDefinition shader, Polygon polygon, float[] floats, object[] textures, float x, float y)
        => Ops.Add(new PaintOp
        {
            Kind = PaintOpKind.Draw,
            Shader = shader.Shifted,
            Polygon = polygon,
            Floats = floats,
            Textures = textures,
            ShiftX = x,
            ShiftY = y,
            Corner = true
        });

    /// <summary>
    /// Record a shader call for each glyph of a text aligned on the view.
    /// </summary>
    public void AddText(ShaderDefinition shader, TextRun text, float[] floats, object[] textures)
    {
        foreach (var glyph in text.Glyphs)
            Ops.Add(new PaintOp
            {
                Kind = PaintOpKind.Draw,
                Shader = shader.Shifted,
                Polygon = glyph.Polygon,
                Floats = floats,
                Textures = textures,
                ShiftX = glyph.X,
                ShiftY = glyph.Y,
                Text = text
            });
    }

    /// <summary>
    /// Record a shader call for each glyph of a text moved from the corner of the view, used by a canvas.
    /// </summary>
    public void AddText(ShaderDefinition shader, TextRun text, float[] floats, object[] textures, float x, float y)
    {
        foreach (var glyph in text.Glyphs)
            AddDraw(shader, glyph.Polygon, floats, textures, x + glyph.X, y + glyph.Y);
    }

    /// <summary>
    /// Record a shader call whose values live on the buffers.
    /// </summary>
    public void AddBuffered(BufferedDraw draw)
        => Ops.Add(new PaintOp { Kind = PaintOpKind.Buffered, Buffer = draw });

    public void AddClip(Area area)
        => Ops.Add(new PaintOp { Kind = PaintOpKind.Clip, Area = area });

    public void AddOffset(float x, float y)
        => Ops.Add(new PaintOp { Kind = PaintOpKind.Offset, Area = new(x, y, 0, 0) });

    public void AddChild(ViewNode child)
        => Ops.Add(new PaintOp { Kind = PaintOpKind.Child, Child = child });
}

/// <summary>
/// Stores polygons reused by many draws.
/// </summary>
static class Geometry
{
    const int limit = 4096;

    static readonly ConditionalWeakTable<Polygon, object> bounds = [];
    static readonly Dictionary<(string, float, IFont, float, Align, Align), TextRun> texts = [];

    public static readonly Polygon UnitRect = Polygons.Rect(0, 0, 0, 2, 2);
    public static readonly Polygon UnitLine = Polygons.Rect(0.5f, 0, 0, 1, 1);

    /// <summary>
    /// Get the glyphs of a text.
    /// </summary>
    public static TextRun Text(string text, float size, IFont font, float maxWidth = float.PositiveInfinity,
        Align horizontal = Align.Center, Align vertical = Align.Center)
    {
        if (texts.Count > limit)
            texts.Clear();

        font ??= Font.Default;
        var key = (text, size, font, maxWidth, horizontal, vertical);
        if (!texts.TryGetValue(key, out var run))
            texts[key] = run = TextRun.Create(text, size, font, maxWidth, horizontal, vertical);
        return run;
    }

    /// <summary>
    /// Get the region covered by a polygon.
    /// </summary>
    public static Area Bounds(Polygon polygon)
        => (Area)bounds.GetValue(polygon, static p =>
        {
            var data = p.GetBufferData();
            float left = float.MaxValue, bottom = float.MaxValue;
            float right = float.MinValue, top = float.MinValue;
            for (int i = 0; i + 1 < data.Length; i += 3)
            {
                left = MathF.Min(left, data[i]);
                right = MathF.Max(right, data[i]);
                bottom = MathF.Min(bottom, data[i + 1]);
                top = MathF.Max(top, data[i + 1]);
            }

            return data.Length == 0 ? default(Area) : new Area(left, bottom, right - left, top - bottom);
        });
}
