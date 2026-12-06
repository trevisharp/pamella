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
    /// Get or set the width of the view. It receives the mouse and is vw inside the shaders.
    /// </summary>
    float Width { get; set; }

    /// <summary>
    /// Get or set the height of the view. It receives the mouse and is vh inside the shaders.
    /// </summary>
    float Height { get; set; }

    /// <summary>
    /// Get or set the identity of this view among the children of its parent, kept by hot reload.
    /// </summary>
    object Key { get; set; }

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
    /// Register a step of what this view draws, run while the condition holds. Call it inside Design; the steps run in order.
    /// </summary>
    [OverloadResolutionPriority(1)]
    void Show(Action paint, Func<bool> when = null)
    {
        ArgumentNullException.ThrowIfNull(paint, nameof(paint));
        Self.AddPaint(when is null ? paint : () =>
        {
            if (when())
                paint();
        });
    }

    /// <summary>
    /// Register inside Design a call of a buffered shader. A change of a value rewrites only its
    /// position, without Paint or composition.
    /// </summary>
    [OverloadResolutionPriority(2)]
    void Show<TCall>(Expression<Func<TCall>> draw, Func<bool> when = null)
        where TCall : BufferedShaderCall
        => Self.AddBuffered(draw, when);

    /// <summary>
    /// Show a child view at this point of the paint order, or register it inside Design.
    /// </summary>
    void Show(View child, Func<bool> when = null)
    {
        ArgumentNullException.ThrowIfNull(child, nameof(child));
        if (Self.Designing)
        {
            if (when is null)
                Self.AddPaint(() => Self.PaintChild(child));
            else Self.AddConditional(child, when);
        }
        else if (when?.Invoke() ?? true)
            Self.PaintChild(child);
    }

    /// <summary>
    /// Show many child views at this point of the paint order, or register them inside Design.
    /// </summary>
    void Show(IEnumerable<View> children, Func<bool> when = null)
    {
        ArgumentNullException.ThrowIfNull(children, nameof(children));
        if (Self.Designing)
        {
            Self.AddPaint(() =>
            {
                if (when?.Invoke() ?? true)
                    PaintAll(children);
            });
            return;
        }

        if (when?.Invoke() ?? true)
            PaintAll(children);
    }

    /// <summary>
    /// Run a shader with all its arguments at this point of the paint order, or register it inside Design.
    /// </summary>
    void Show(Shader shader, Func<bool> when = null)
    {
        ArgumentNullException.ThrowIfNull(shader, nameof(shader));
        if (Self.Designing)
        {
            Self.AddPaint(() =>
            {
                if (when?.Invoke() ?? true)
                    shader();
            });
            return;
        }

        if (when?.Invoke() ?? true)
            shader();
    }

    /// <summary>
    /// Register a step of what this view draws. Call it inside Design; the steps run in order.
    /// </summary>
    [Obsolete("Use Show.")]
    [OverloadResolutionPriority(1)]
    void Paint(Action paint) => Show(paint);

    /// <summary>
    /// Paint a child view at this point of the paint order, or register it inside Design.
    /// </summary>
    [Obsolete("Use Show.")]
    void Paint(View child) => Show(child);

    /// <summary>
    /// Register inside Design a shader call whose values live on the buffers.
    /// </summary>
    [Obsolete("Use buffered(shader) and Show(() => face(...)).")]
    [OverloadResolutionPriority(2)]
    void Paint<TShader>(Expression<Func<BufferValues<TShader>>> values, Func<bool> when = null)
        => Self.AddBuffered(values, when);

    /// <summary>
    /// Register inside Design a child view shown only while a condition holds.
    /// </summary>
    [Obsolete("Use Show.")]
    void Paint(View child, Func<bool> when) => Show(child, when);

    /// <summary>
    /// Paint many child views at this point of the paint order, or register them inside Design.
    /// </summary>
    [Obsolete("Use Show.")]
    void Paint(IEnumerable<View> children) => Show(children);

    /// <summary>
    /// Run a shader with all its arguments at this point of the paint order, or register it inside Design.
    /// </summary>
    [Obsolete("Use Show.")]
    void Paint(Shader shader) => Show(shader);

    private void PaintAll(IEnumerable<View> children)
    {
        foreach (var child in children)
            Self.PaintChild(child);
    }
}
