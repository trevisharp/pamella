/* Author:  Leonardo Trevisan Silio
 * Date:    29/11/2026
 */
using System;
using System.Collections.Generic;

using Blindness.Bind;
using Blindness.Bind.Boxes;

namespace Pamella;

/// <summary>
/// Stores the boxes shared by the views of a type with the same key.
/// </summary>
static class SharedGroups
{
    static readonly Dictionary<(Type View, string Property, object Key), object> groups = [];

    public static ValueBox<T> Get<T>(Type view, string property, object key, T initial)
    {
        lock (groups)
        {
            if (!groups.TryGetValue((view, property, key), out var group))
                groups[(view, property, key)] = group = new ValueBox<T>(initial);
            return (ValueBox<T>)group;
        }
    }
}

/// <summary>
/// Represents a property of a view that uses the box of its group.
/// </summary>
abstract class SharedLink : IDisposable
{
    /// <summary>
    /// Move the property to the box of its group. Called when the view mounts.
    /// </summary>
    public abstract void Join();

    public abstract void Dispose();
}

/// <summary>
/// Represents a property of a view that uses the box of its group.
/// </summary>
sealed class SharedLink<T> : SharedLink, IBufferUpdate
{
    readonly ViewNode view;
    readonly string property;
    readonly BufferExpression key;
    ValueBox<T> group;

    public SharedLink(ViewNode view, string property, Func<object> key)
    {
        this.view = view;
        this.property = property;
        this.key = new(key, this);
    }

    public ViewNode View => view;

    public override void Join()
    {
        key.Refresh();
        Move();
    }

    public void Update()
    {
        if (view.Mounted && key.Refresh())
            Move();
    }

    void Move()
    {
        var box = Binding.Get(view).Dictionary.GetBox(property, typeof(T));
        var type = ViewRegistry.FindByConcrete(view.GetType()) ?? view.GetType();
        var target = SharedGroups.Get(type, property, key.Value, ((IBox<T>)box).Open());
        if (ReferenceEquals(target, group))
            return;

        group = target;
        Box.SetInner(box, target);
    }

    public override void Dispose() => key.Dispose();
}
