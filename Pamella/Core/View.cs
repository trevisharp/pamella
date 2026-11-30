/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Threading;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Collections.Generic;

using Blindness.Core;
using Blindness.Factory;

namespace Pamella;

/// <summary>
/// Represents a unit of composition, position and drawing.
/// </summary>
[Ignore]
[ConcreteBase(typeof(ViewNode))]
public interface View : INode
{
    private ViewNode Self => (ViewNode)(object)this;

    /// <summary>
    /// Get or set the horizontal position relative to the parent.
    /// </summary>
    float LocalX { get; set; }

    /// <summary>
    /// Get or set the vertical position relative to the parent.
    /// </summary>
    float LocalY { get; set; }

    /// <summary>
    /// Get the horizontal position on the window.
    /// </summary>
    float X => Self.GlobalX;

    /// <summary>
    /// Get the vertical position on the window.
    /// </summary>
    float Y => Self.GlobalY;

    /// <summary>
    /// Get the view that contains this view.
    /// </summary>
    View Parent => Self.ParentNode as View;

    /// <summary>
    /// Get or set the depth group of this view and of its children.
    /// </summary>
    Layer Layer
    {
        get => Self.ViewLayer;
        set => Self.ViewLayer = value;
    }

    /// <summary>
    /// Get the token cancelled when this component really dies.
    /// </summary>
    CancellationToken StateToken => Self.StateToken;

    /// <summary>
    /// Get the token cancelled when this instance is replaced.
    /// </summary>
    CancellationToken LoadToken => Self.LoadToken;

    /// <summary>
    /// Request a new Paint of this view.
    /// </summary>
    void Invalidate();

    /// <summary>
    /// Run the State function of this component again.
    /// </summary>
    void ReloadState() => Self.ReloadState();

    /// <summary>
    /// Register a step of what this view draws. Call it inside Design; the steps run in order.
    /// </summary>
    [OverloadResolutionPriority(1)]
    void Paint(Action paint) => Self.AddPaint(paint);

    /// <summary>
    /// Paint a child view at this point of the paint order, or register it inside Design.
    /// </summary>
    void Paint(View child)
    {
        ArgumentNullException.ThrowIfNull(child, nameof(child));
        if (Self.Designing)
            Self.AddPaint(() => Self.PaintChild(child));
        else Self.PaintChild(child);
    }

    /// <summary>
    /// Register inside Design a shader call whose values live on the buffers. A change of a value
    /// rewrites only its position, without Paint or composition.
    /// </summary>
    [OverloadResolutionPriority(2)]
    void Paint<TShader>(Expression<Func<BufferValues<TShader>>> values, Func<bool> when = null)
        => Self.AddBuffered(values, when);

    /// <summary>
    /// Register inside Design a child view shown only while a condition holds.
    /// </summary>
    void Paint(View child, Func<bool> when)
        => Self.AddConditional(child, when);

    /// <summary>
    /// Paint many child views at this point of the paint order, or register them inside Design.
    /// </summary>
    void Paint(IEnumerable<View> children)
    {
        ArgumentNullException.ThrowIfNull(children, nameof(children));
        if (Self.Designing)
        {
            Self.AddPaint(() => PaintAll(children));
            return;
        }

        PaintAll(children);
    }

    /// <summary>
    /// Run a shader with all its arguments at this point of the paint order, or register it inside Design.
    /// </summary>
    void Paint(Shader shader)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        if (Self.Designing)
            Self.AddPaint(() => shader());
        else shader();
    }

    private void PaintAll(IEnumerable<View> children)
    {
        foreach (var child in children)
            Self.PaintChild(child);
    }
}
