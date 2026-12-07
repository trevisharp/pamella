/* Author:  Leonardo Trevisan Silio
 * Date:    30/11/2026
 */
using System;
using System.Collections.Generic;

using Radiance;
using Radiance.Bufferings;
using Radiance.Primitives;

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
/// Represents a shape: a shared geometry and a transformation of its points.
/// </summary>
sealed class ShapeDefinition(Delegate transform, Polygon geometry, int count)
{
    public Polygon Geometry => geometry;
    public int Count => count;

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
    }

    internal ShapeDefinition Shape { get; }
    internal float[] Values { get; }
}

/// <summary>
/// The shapes ready to use. Each one goes from (-1, -1) to (1, 1), and place() fits it on the view.
/// </summary>
public static class Shapes
{
    const int limit = 1024;
    static readonly Dictionary<int, Polygon> circles = [];

    /// <summary>
    /// Get a square from (-1, -1) to (1, 1).
    /// </summary>
    public static Polygon Rect => Pamella.Geometry.UnitRect;

    /// <summary>
    /// Get a circle of radius 1.
    /// </summary>
    public static Polygon Ellipse => Polygons.Circle;

    /// <summary>
    /// Get a regular polygon of radius 1 with a number of points, starting at the angle 0.
    /// </summary>
    public static Polygon Circle(int points = 64)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(points, 3, nameof(points));
        if (circles.Count > limit)
            circles.Clear();

        if (!circles.TryGetValue(points, out var polygon))
            circles[points] = polygon = Polygons.Ellipse(1, 1, points);
        return polygon;
    }

    /// <summary>
    /// Get a polygon from its points, between (-1, -1) and (1, 1). Prefer the shapes ready to use.
    /// </summary>
    public static Polygon Polygon(params Vec2[] points)
        => Polygons.FromData(points);

    /// <summary>
    /// Get a rectangle with round corners whose radius is kept in pixels by place().
    /// </summary>
    public static Shape<float> RoundRect => field ??= Utils.shape(
        (val radius) =>
        {
            var p = pos;
            var rx = min(radius / (Utils.vw / 2), 1f);
            var ry = min(radius / (Utils.vh / 2), 1f);
            pos = vec(
                (1 - rx) * sign(p.x) + rx * p.x,
                (1 - ry) * sign(p.y) + ry * p.y,
                p.z);
        },
        Polygons.Circle);
}
