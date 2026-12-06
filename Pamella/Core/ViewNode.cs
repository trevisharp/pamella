/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Linq.Expressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.Concurrent;

using Blindness.Bind;
using Blindness.Bind.Boxes;
using Blindness.Core;

namespace Pamella;

/// <summary>
/// The base class of all generated views.
/// </summary>
public abstract partial class ViewNode : Node
{
    static readonly ConcurrentDictionary<(Type, string), (nint Pointer, bool ReturnsTask)> hidden = new();

    [ThreadStatic] internal static ViewNode Owner;
    [ThreadStatic] internal static ViewNode Behaving;
    [ThreadStatic] static ViewNode painting;

    readonly List<Action> cleanups = [];
    readonly HashSet<ViewNode> children = [];
    readonly Dictionary<string, int> slotCounters = [];
    CancellationTokenSource loadSource;
    readonly List<Action> paints = [];
    readonly List<IDisposable> retained = [];
    readonly List<SharedLink> links = [];
    readonly List<LambdaExpression> designBinds = [];
    readonly HashSet<string> locals = [];
    HashSet<INotifyBox> paintReads = [];
    bool designing;
    int paintPass;
    IBox<float, float> localX, localY, width, height;

    internal PaintList PaintOps { get; } = new();
    internal ViewNode ParentNode { get; set; }
    internal ContextNode Context { get; private set; }
    internal bool Mounted { get; private set; }
    internal bool Painted { get; private set; }
    internal bool Declared { get; } = Owner is { designing: true };
    internal int ShownIn { get; private set; } = -1;
    internal ViewEvents Events { get; private set; }
    internal Layer ViewLayer { get; set; }
    internal int ComposedAt { get; set; } = -1;
    internal int Region { get; set; } = -1;
    internal float ComposedX { get; set; }
    internal float ComposedY { get; set; }
    internal bool ComposedShifts { get; set; }
    internal float ParentOffsetX { get; set; }
    internal float ParentOffsetY { get; set; }
    internal bool Shown { get; set; } = true;
    internal bool Concealed { get; set; }
    internal List<BufferRow> Rows { get; } = [];

    internal float LocalXValue => (localX ??= Binding.Get(this).Dictionary.GetOrCreate<float>("LocalX")).Open();
    internal float LocalYValue => (localY ??= Binding.Get(this).Dictionary.GetOrCreate<float>("LocalY")).Open();
    internal float WidthValue => (width ??= Binding.Get(this).Dictionary.GetOrCreate<float>("Width")).Open();
    internal float HeightValue => (height ??= Binding.Get(this).Dictionary.GetOrCreate<float>("Height")).Open();
    internal object KeyValue => Binding.Get(this).Dictionary.GetOrCreate<object>("Key").Open();

    internal float GlobalX => ParentNode is null
        ? LocalXValue
        : ParentNode.GlobalX + ParentOffsetX + LocalXValue;

    internal float GlobalY => ParentNode is null
        ? LocalYValue
        : ParentNode.GlobalY + ParentOffsetY + LocalYValue;

    internal CancellationToken StateToken => Context?.StateSource.Token ?? CancellationToken.None;
    internal CancellationToken LoadToken => loadSource?.Token ?? CancellationToken.None;

    protected internal virtual void CallDesign() { }
    protected internal virtual void CallBehaviour() { }
    protected internal virtual void CallReloaded() { }
    protected internal virtual Task CallState() => null;
    protected internal virtual Task CallLoad() => null;
    protected internal virtual Task CallUnload() => null;
    protected internal virtual bool HasTick => false;
    protected internal virtual void CallTick(float dt) { }
    protected internal virtual void WireInvalidation() { }

    /// <summary>
    /// Join the tasks returned by the lifecycle functions.
    /// </summary>
    protected static Task Join(List<Task> tasks)
    {
        tasks.RemoveAll(task => task is null);
        return tasks.Count switch
        {
            0 => null,
            1 => tasks[0],
            _ => Task.WhenAll(tasks)
        };
    }

    /// <summary>
    /// Call a interface function hidden by a member of the node with same name.
    /// </summary>
    protected Task InvokeHidden(Type owner, string name)
    {
        var (pointer, returnsTask) = hidden.GetOrAdd((owner, name), static key =>
        {
            var method = key.Item1.GetMethod(
                key.Item2,
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly,
                Type.EmptyTypes);
            return (method.MethodHandle.GetFunctionPointer(), method.ReturnType == typeof(Task));
        });

        if (returnsTask)
            return ((Func<Task>)Activator.CreateInstance(typeof(Func<Task>), this, pointer))();

        ((Action)Activator.CreateInstance(typeof(Action), this, pointer))();
        return null;
    }

    /// <summary>
    /// Invalidate the view when a property, or anything read by its binding, changes value.
    /// </summary>
    protected void Watch<T>(string name)
    {
        var box = Binding.Get(this).Dictionary.GetOrCreate<T>(name);
        HashSet<INotifyBox> reads = [];
        T last = default;
        Action changed = null;

        void track()
        {
            HashSet<INotifyBox> current = [];
            last = BoxTracker.Track(box.Open, current);
            foreach (var read in reads)
                if (!current.Contains(read))
                    read.Changed -= changed;
            foreach (var read in current)
                if (!reads.Contains(read))
                    read.Changed += changed;
            reads = current;
        }

        void watchOnly()
        {
            foreach (var read in reads)
                if (!ReferenceEquals(read, box))
                    read.Changed -= changed;
            if (!reads.Contains((INotifyBox)box))
                ((INotifyBox)box).Changed += changed;
            reads = [ (INotifyBox)box ];
        }

        changed = () =>
        {
            if (IsLazy<T>(box))
            {
                watchOnly();
                if (Repaints(box))
                    Invalidate();
                return;
            }

            var old = last;
            track();
            if (!EqualityComparer<T>.Default.Equals(old, last) && Repaints(box))
                Invalidate();
        };

        if (IsLazy<T>(box))
            watchOnly();
        else track();
        cleanups.Add(() =>
        {
            foreach (var read in reads)
                read.Changed -= changed;
        });
    }

    /// <summary>
    /// Get if a change of a property needs a new Paint. Values only read by buffered draws do not.
    /// </summary>
    bool Repaints(object box)
        => retained.Count == 0 || paintReads.Contains((INotifyBox)box);

    static bool IsLazy<T>(object box)
    {
        object inner = box;
        while (inner is InnerBox<T> outer)
            inner = outer.Inner;
        return inner is ComputedBox<T>;
    }

    /// <summary>
    /// Run the Design function when the node is created.
    /// </summary>
    public override void Load()
    {
        var previous = Owner;
        Owner = this;
        designing = true;
        paints.Clear();
        foreach (var item in retained)
            item.Dispose();
        retained.Clear();
        foreach (var link in links)
            link.Dispose();
        links.Clear();
        designBinds.Clear();
        locals.Clear();
        try
        {
            CallDesign();
            designing = false;
            foreach (var source in designBinds)
                LocalBinds.Apply(this, source);
        }
        finally
        {
            designing = false;
            Owner = previous;
        }
    }

    internal bool Designing => designing;

    internal void AddDesignBind(LambdaExpression source)
        => designBinds.Add(source);

    internal void MarkLocal(string property)
        => locals.Add(property);

    internal bool IsLocal(string property)
        => locals.Contains(property);

    internal void AddPaint(Action function)
    {
        ArgumentNullException.ThrowIfNull(function, nameof(function));
        if (!designing)
            throw new InvalidOperationException(
                $"{Name(this)} called Show(() => ...) outside Design. Register it inside Design.");

        paints.Add(function);
    }

    internal void AddBuffered(LambdaExpression values, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(values, nameof(values));
        var draw = new BufferedDraw(this, BufferCompiler.Compile(values), when);
        AddPaint(() =>
        {
            draw.Prepare();
            PaintOps.AddBuffered(draw);
        });
        retained.Add(draw);
    }

    internal void AddShared<T>(string property, Func<object> key)
    {
        if (!designing)
            throw new InvalidOperationException(
                $"{Name(this)} called shared(...) outside Design. Share the property inside Design.");

        links.Add(new SharedLink<T>(this, property, key));
    }

    internal void AddConditional(View view, Func<bool> when)
    {
        ArgumentNullException.ThrowIfNull(view, nameof(view));
        ArgumentNullException.ThrowIfNull(when, nameof(when));
        var condition = new ChildCondition(this, (ViewNode)(object)view, when);
        AddPaint(() =>
        {
            condition.Prepare();
            PaintChild(view);
        });
        retained.Add(condition);
    }

    /// <summary>
    /// Request a new Paint of this view.
    /// </summary>
    public void Invalidate()
    {
        if (!Mounted)
            return;

        if (painting is ViewNode source)
            throw new InvalidOperationException(
                $"{Name(source)}.Paint() invalidated {Name(this)}. Move the state change out of Paint.");

        Scene.MarkDirty(this);
    }

    static string Name(ViewNode view)
        => ViewRegistry.FindByConcrete(view.GetType())?.Name ?? view.GetType().Name;

    internal void AddCleanup(Action cleanup)
        => cleanups.Add(cleanup);

    internal void AddChild(ViewNode child)
    {
        if (child.ParentNode is not null && child.ParentNode != this)
            child.ParentNode.children.Remove(child);

        child.ParentNode = this;
        children.Add(child);
    }

    internal void PaintChild(View view)
    {
        if (painting != this)
            throw new InvalidOperationException(
                $"{Name(this)} called Show(child) outside Design and outside its paint.");

        var child = (ViewNode)(object)view;
        AddChild(child);
        child.EnsureReady(this, SlotOf(child));
        child.ShownIn = paintPass;
        PaintOps.AddChild(child);
    }

    string SlotOf(ViewNode child)
    {
        var type = child.GetType().FullName;
        if (child.KeyValue is { } key)
            return $"{type}:{key}";

        slotCounters.TryGetValue(type, out var index);
        slotCounters[type] = index + 1;
        return $"{type}#{index}";
    }

    /// <summary>
    /// Mount this view and record its first Paint when needed.
    /// </summary>
    internal void EnsureReady(ViewNode parent, string slot)
    {
        if (!Mounted)
            Mount(parent?.ContextFor(this, slot) ?? new ContextNode(null, slot));

        if (!Painted)
            Repaint();
    }

    /// <summary>
    /// Get the context of a child. A child made inside a step replaces the one made there before;
    /// a child made inside Design never takes the context of another one alive.
    /// </summary>
    ContextNode ContextFor(ViewNode child, string slot)
    {
        var context = EnsureContext();
        var target = context.GetChild(slot);
        if (Holder(target, child) is not { } holder)
            return target;

        if (!holder.Declared && !child.Declared && !ShownNow(holder))
            return target;

        if (child.KeyValue is { } key)
            throw new InvalidOperationException(
                $"{Name(this)} shows two {Name(child)} views with the key '{key}'. Give each one its own key.");

        for (int i = 1; ; i++)
        {
            target = context.GetChild($"{slot}.{i}");
            if (Holder(target, child) is null)
                return target;
        }
    }

    bool ShownNow(ViewNode child)
        => child.ParentNode == this && child.ShownIn == paintPass;

    static ViewNode Holder(ContextNode context, ViewNode child)
        => context.Instance is { Mounted: true } other
            && other != child
            && other.Generation == child.Generation
                ? other
                : null;

    internal ContextNode EnsureContext()
        => Context ?? new ContextNode(null, GetType().FullName);

    internal void Mount(ContextNode context)
    {
        if (Mounted)
            return;

        var old = context.Instance;
        var reloading = old is not null && old != this && old.Generation != Generation;
        var replacing = old is { Mounted: true } && old != this && !reloading;
        Context = context;
        if (reloading || replacing)
            TakeOver(old);
        if (replacing)
            old.Retire();
        context.Instance = this;

        var previous = Owner;
        var previousPainting = painting;
        Owner = this;
        painting = null;
        try
        {
            WireInvalidation();
            WatchPosition();
            foreach (var link in links)
                link.Join();

            Events = new ViewEvents();
            Behaving = this;
            try { CallBehaviour(); }
            finally { Behaving = null; }

            Mounted = true;
            Scene.Track(this);
            CaptureBaseline();

            if (!context.StateStarted)
                StartState();

            loadSource = new CancellationTokenSource();
            Scene.Observe(CallLoad(), this, "Load");

            if (reloading)
                CallReloaded();
        }
        finally
        {
            Owner = previous;
            painting = previousPainting;
        }

        Scene.MarkDirty(this);
    }

    internal void ReloadState()
    {
        if (Context is null)
            return;

        Context.RestartState();
        StartState();
    }

    void StartState()
    {
        Context.StateStarted = true;
        Context.StateTask = CallState();
        Scene.Observe(Context.StateTask, this, "State");
    }

    void WatchPosition()
    {
        var dictionary = Binding.Get(this).Dictionary;
        var x = (INotifyBox)dictionary.GetOrCreate<float>("LocalX");
        var y = (INotifyBox)dictionary.GetOrCreate<float>("LocalY");
        var w = (INotifyBox)dictionary.GetOrCreate<float>("Width");
        var h = (INotifyBox)dictionary.GetOrCreate<float>("Height");
        Action moved = Scene.MarkComposition;
        Action resized = () =>
        {
            Scene.Resize(this);
            if (Events?.Resize is Action<float, float> handler)
                Scene.Guard(this, () => handler(WidthValue, HeightValue));
        };
        x.Changed += moved;
        y.Changed += moved;
        w.Changed += resized;
        h.Changed += resized;
        cleanups.Add(() =>
        {
            x.Changed -= moved;
            y.Changed -= moved;
            w.Changed -= resized;
            h.Changed -= resized;
        });
    }

    /// <summary>
    /// Record again the paint list of this view.
    /// </summary>
    internal void Repaint()
    {
        PaintOps.Clear();
        slotCounters.Clear();
        paintPass++;
        Painted = true;
        Scene.MarkComposition();

        if (paints.Count == 0)
            return;

        var previousOwner = Owner;
        var previousPaint = PaintList.Current;
        var previousPainting = painting;
        Owner = this;
        PaintList.Current = PaintOps;
        painting = this;
        try
        {
            if (retained.Count == 0)
                RunPaints();
            else
            {
                HashSet<INotifyBox> reads = [];
                BoxTracker.Track(RunPaints, reads);
                paintReads = reads;
            }
        }
        finally
        {
            painting = previousPainting;
            PaintList.Current = previousPaint;
            Owner = previousOwner;
        }
    }

    bool RunPaints()
    {
        foreach (var paint in paints)
            paint();
        return true;
    }

    /// <summary>
    /// Get the area of this view in local coordinates.
    /// </summary>
    internal Area MeasureArea()
        => new(0, 0, WidthValue, HeightValue);

    /// <summary>
    /// Release the links of this instance keeping the component alive.
    /// </summary>
    internal void Detach()
    {
        Mounted = false;
        Scene.Untrack(this);
        Events = null;
        loadSource?.Cancel();
        loadSource = null;
        foreach (var cleanup in cleanups)
            cleanup();
        cleanups.Clear();
        foreach (var item in retained)
            item.Dispose();
        foreach (var link in links)
            link.Dispose();
        base.Unload();

        foreach (var child in children.ToArray())
            child.Detach();
    }

    /// <summary>
    /// Leave the tree after a new instance took the place of this one.
    /// </summary>
    void Retire()
    {
        ParentNode?.children.Remove(this);
        Detach();
    }

    /// <summary>
    /// End this component and its children.
    /// </summary>
    public override void Unload()
    {
        foreach (var child in children.ToArray())
            child.Unload();

        if (Mounted)
            Scene.Observe(CallUnload(), this, "Unload");

        Context?.End();
        Detach();
    }

    partial void TakeOver(ViewNode old);
    partial void CaptureBaseline();
}
