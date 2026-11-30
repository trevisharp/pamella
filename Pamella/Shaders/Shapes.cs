/* Author:  Leonardo Trevisan Silio
 * Date:    30/11/2026
 */
using System;

using Radiance;
using Radiance.Bufferings;

namespace Pamella;

using static Radiance.Utils;

/// <summary>
/// Represents a shape drawn by moving the points of a shared geometry on the GPU.
/// </summary>
public delegate Polygon Shape<in T1>(T1 a1);

/// <summary>
/// Represents a shape drawn by moving the points of a shared geometry on the GPU.
/// </summary>
public delegate Polygon Shape<in T1, in T2>(T1 a1, T2 a2);

/// <summary>
/// Represents a shape drawn by moving the points of a shared geometry on the GPU.
/// </summary>
public delegate Polygon Shape<in T1, in T2, in T3>(T1 a1, T2 a2, T3 a3);

/// <summary>
/// Represents a shape drawn by moving the points of a shared geometry on the GPU.
/// </summary>
public delegate Polygon Shape<in T1, in T2, in T3, in T4>(T1 a1, T2 a2, T3 a3, T4 a4);

/// <summary>
/// Represents a shape: a shared geometry, a transformation of its points and its bounds.
/// </summary>
sealed class ShapeDefinition(Delegate transform, Polygon geometry, Func<float[], Area> bounds, int count)
{
    public Polygon Geometry => geometry;
    public int Count => count;

    public Area Bounds(float[] values) => bounds(values);

    /// <summary>
    /// Move the points of the geometry. Called while the shader is generated.
    /// </summary>
    public void Apply(object[] values) => transform.DynamicInvoke(values);
}

/// <summary>
/// Represents a polygon made by a shape. Its geometry is shared, and its values go to the buffers.
/// </summary>
sealed class ParametricPolygon : Polygon
{
    static readonly float[] empty = [];

    internal ParametricPolygon(ShapeDefinition shape, float[] values) : base(empty)
    {
        Shape = shape;
        Values = values;
        Area = shape.Bounds(values);
    }

    internal ShapeDefinition Shape { get; }
    internal float[] Values { get; }
    internal Area Area { get; }
}

/// <summary>
/// The shapes ready to use. Each one has its corner on the origin of the view, like Rect.
/// </summary>
public static class Shapes
{
    /// <summary>
    /// Get a shape of a rectangle.
    /// </summary>
    public static Shape<float, float> Rect => field ??= Utils.shape(
        (val width, val height) =>
        {
            var p = pos;
            pos = vec(p.x * width, p.y * height, p.z);
        },
        Pamella.Geometry.UnitRect,
        (width, height) => new Area(0, 0, width, height));

    /// <summary>
    /// Get a shape of an ellipse inside a rectangle.
    /// </summary>
    public static Shape<float, float> Ellipse => field ??= Utils.shape(
        (val width, val height) =>
        {
            var p = pos;
            pos = vec(width / 2 + p.x * width / 2, height / 2 + p.y * height / 2, p.z);
        },
        Polygons.Circle,
        (width, height) => new Area(0, 0, width, height));

    /// <summary>
    /// Get a shape of a rectangle with round corners.
    /// </summary>
    public static Shape<float, float, float> RoundRect => field ??= Utils.shape(
        (val width, val height, val radius) =>
        {
            var p = pos;
            pos = vec(
                width / 2 + (width / 2 - radius) * sign(p.x) + radius * p.x,
                height / 2 + (height / 2 - radius) * sign(p.y) + radius * p.y,
                p.z);
        },
        Polygons.Circle,
        (width, height, radius) => new Area(0, 0, width, height));
}
