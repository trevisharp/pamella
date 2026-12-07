/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq.Expressions;
using System.Collections.Generic;

using Blindness.Bind;

namespace Pamella;

/// <summary>
/// Represents a constructor argument received by a dynamic parameter.
/// </summary>
public interface IBindable
{
    void ApplyTo(View view, Type owner, string property);
}

/// <summary>
/// Represents a constructor argument: absent, a fixed value or a binding.
/// </summary>
public readonly struct Bindable<T> : IBindable
{
    public T Value { get; }
    public bool HasValue { get; }
    public Expression<Func<T>> Source { get; }
    public bool IsBound => Source is not null;

    Bindable(T value)
    {
        Value = value;
        HasValue = true;
        Source = null;
    }

    public Bindable(Expression<Func<T>> source)
    {
        Value = default;
        HasValue = false;
        Source = source;
    }

    public static implicit operator Bindable<T>(T value) => new(value);

    public static implicit operator Bindable<T>(System.Dynamic.DynamicObject value)
        => new((T)DrawingResource.Become(value, typeof(T)));

    /// <summary>
    /// Apply this argument to a property of another type.
    /// </summary>
    public void ApplyTo(View view, Type owner, string property)
    {
        LocalBinds.Consume(Source);
        var info = owner.GetProperty(property);
        if (HasValue)
            info.SetValue(view, Value);
        else if (IsBound && info.PropertyType == typeof(T))
            ViewFactory.Bind(view, owner, property, Source);
        else if (IsBound)
            ViewFactory.BindComputed(view, property, info.PropertyType, Source.Compile());
    }
}

/// <summary>
/// Represents a readonly box computed from the boxes read by a function, only when it is read.
/// </summary>
sealed class ComputedBox<T> : IBox<T>, INotifyBox, IDisposable
{
    readonly Func<T> function;
    readonly Action<T> replace;
    HashSet<INotifyBox> reads = [];
    T value;
    bool stale = true;

    public ComputedBox(Func<T> function, Action<T> replace = null)
    {
        this.function = function;
        this.replace = replace;
    }

    public event Action Changed;

    public bool IsReadonly => true;

    public T Open()
    {
        BoxTracker.Read(this);
        if (stale)
            Refresh();
        return value;
    }

    public void Place(T value)
    {
        if (replace is null)
            throw new InvalidOperationException("A computed binding cannot receive values.");

        replace(value);
    }

    public void Dispose()
    {
        foreach (var box in reads)
            box.Changed -= OnChanged;
        reads = [];
    }

    void Refresh()
    {
        HashSet<INotifyBox> current = [];
        value = BoxTracker.Track(function, current);
        stale = false;

        foreach (var box in reads)
            if (!current.Contains(box))
                box.Changed -= OnChanged;

        foreach (var box in current)
            if (!reads.Contains(box))
                box.Changed += OnChanged;

        reads = current;
    }

    void OnChanged()
    {
        if (stale)
            return;

        stale = true;
        Changed?.Invoke();
    }
}
