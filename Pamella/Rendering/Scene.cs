/* Author:  Leonardo Trevisan Silio
 * Date:    18/11/2026
 */
using System;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Collections.Generic;

using Blindness.Core;
using Radiance;
using Radiance.Bufferings;

namespace Pamella;

/// <summary>
/// Represents a rectangle of the window used as scissor.
/// </summary>
readonly record struct Scissor(int X, int Y, int Width, int Height)
{
    public Area Area => new(X, Y, Width, Height);

    /// <summary>
    /// Get this rectangle on the window after the transformation of the screen.
    /// </summary>
    public Scissor OnScreen()
        => App.Zoom == 1 && App.Pan.X == 0 && App.Pan.Y == 0
            ? this
            : From(new Area(X * App.Zoom + App.Pan.X, Y * App.Zoom + App.Pan.Y, Width * App.Zoom, Height * App.Zoom));

    public static Scissor From(Area area)
    {
        var left = (int)MathF.Floor(area.X);
        var bottom = (int)MathF.Floor(area.Y);
        var right = (int)MathF.Ceiling(area.X + area.Width);
        var top = (int)MathF.Ceiling(area.Y + area.Height);
        return new(left, bottom, Math.Max(0, right - left), Math.Max(0, top - bottom));
    }
}

/// <summary>
/// Represents the region where a view receives input.
/// </summary>
readonly record struct HitRegion(ViewNode View, Area Area, Scissor? Scissor);

/// <summary>
/// Represents the draws that share a shader, a polygon and a scissor.
/// </summary>
sealed class Batch(CanonicalShader shader, Polygon polygon, Scissor? scissor, object[] textures, int stride)
{
    float[] data = new float[stride * 8];
    readonly List<Area> areas = [];
    readonly List<(ViewNode View, BufferedDraw Draw, bool Hidden)> owners = [];

    public ShaderDefinition Definition { get; init; }
    public CanonicalShader Shader => shader;
    public Polygon Polygon => polygon;
    public Scissor? Scissor => scissor;
    public object[] Textures => textures;
    public int Stride => stride;
    public float[] Data => data;
    public int Count { get; private set; }
    public Area Bounds { get; private set; }
    public List<(ViewNode View, BufferedDraw Draw, bool Hidden)> Owners => owners;

    public bool Matches(CanonicalShader otherShader, Polygon otherPolygon, Scissor? otherScissor, object[] otherTextures)
    {
        if (shader != otherShader || polygon != otherPolygon || scissor != otherScissor)
            return false;

        for (int i = 0; i < textures.Length; i++)
            if (textures[i] != otherTextures[i])
                return false;

        return true;
    }

    public void Add(float[] floats, Area area, float order, ViewNode view, BufferedDraw draw, bool hidden)
    {
        if ((Count + 1) * stride > data.Length)
            Array.Resize(ref data, data.Length * 2);

        var start = Count * stride;
        Array.Copy(floats, 0, data, start, floats.Length);
        data[start + floats.Length] = area.X + area.Width / 2;
        data[start + floats.Length + 1] = area.Y + area.Height / 2;
        data[start + floats.Length + 2] = area.Width;
        data[start + floats.Length + 3] = area.Height;
        data[start + floats.Length + 4] = order;
        Bounds = Count == 0 ? area : Bounds.Union(area);
        areas.Add(area);
        owners.Add((view, draw, hidden));
        Count++;
    }

    /// <summary>
    /// Get whether a draw of this batch covers part of an area.
    /// </summary>
    public bool Overlaps(Area area)
    {
        if (!Bounds.Overlaps(area))
            return false;

        foreach (var own in areas)
            if (own.Overlaps(area))
                return true;

        return false;
    }
}

/// <summary>
/// Stores on GPU buffers the instances of a batch.
/// </summary>
sealed class BatchStore(CanonicalShader shader, Polygon polygon, object[] textures, bool[] textureSlots)
{
    const float hiddenDepth = 1_000_000f;

    BufferData[] columns;
    object[] args;
    int capacity;
    int used;

    public int IdleFrames { get; set; }

    public void Upload(Batch batch, float depthScale)
    {
        Reserve(batch.Count);

        var data = batch.Data;
        var stride = batch.Stride;
        for (int column = 0; column < stride; column++)
        {
            var target = columns[column];
            var isDepth = column == stride - 1;
            for (int i = 0; i < batch.Count; i++)
            {
                var value = data[i * stride + column];
                if (isDepth)
                    value = batch.Owners[i].Hidden ? hiddenDepth : value * depthScale;
                if (target[i] != value)
                    target[i] = value;
            }
        }

        var depth = columns[stride - 1];
        for (int i = batch.Count; i < used; i++)
            depth[i] = hiddenDepth;
        used = batch.Count;
    }

    /// <summary>
    /// Write a float of a row without a new composition.
    /// </summary>
    public void Write(int row, int column, float value)
        => columns[column][row] = value;

    /// <summary>
    /// Write the center and the size of the view of a row without a new composition.
    /// </summary>
    public void WriteView(int row, float x, float y, float width, float height)
    {
        var start = columns.Length - ShaderDefinition.ViewFloats;
        columns[start][row] = x;
        columns[start + 1][row] = y;
        columns[start + 2][row] = width;
        columns[start + 3][row] = height;
    }

    /// <summary>
    /// Show or hide a row keeping its depth.
    /// </summary>
    public void Show(BufferRow row, bool visible)
        => columns[^1][row.Row] = visible ? row.Depth : hiddenDepth;

    public void Draw()
        => shader.Render.TryInvoke(null, args, out _);

    public void Dispose()
    {
        if (columns is null)
            return;

        foreach (var column in columns)
            column.Dispose();
    }

    void Reserve(int count)
    {
        if (count <= capacity)
            return;

        Dispose();
        capacity = (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)Math.Max(count, 1));
        used = 0;

        var floatCount = textureSlots.Count(isTexture => !isTexture) + ShaderDefinition.ViewFloats;
        columns = new BufferData[floatCount];
        for (int i = 0; i < floatCount; i++)
        {
            var isDepth = i == floatCount - 1;
            columns[i] = Buffers.Create(capacity, _ => isDepth ? hiddenDepth : 0f);
        }

        args = new object[textureSlots.Length + 1 + ShaderDefinition.ViewFloats];
        args[0] = polygon * capacity;
        int floatIndex = 0, textureIndex = 0;
        for (int i = 0; i < textureSlots.Length; i++)
            args[i + 1] = textureSlots[i] ? textures[textureIndex++] : columns[floatIndex++];
        for (int i = 0; i < ShaderDefinition.ViewFloats; i++)
            args[textureSlots.Length + 1 + i] = columns[floatIndex++];
    }
}

/// <summary>
/// Runs the frames of the application: Tick, Paint, composition and draw.
/// </summary>
public static class Scene
{
    const int searchLimit = 128;
    const int maxPaintRounds = 8;
    const int idleLimit = 240;

    readonly record struct StoreKey(CanonicalShader Shader, Polygon Polygon, int Index, string Textures);
    readonly record struct Deferred(ViewNode View, float X, float Y, bool Hidden);

    static readonly HashSet<ViewNode> dirty = [];
    static readonly HashSet<IBufferUpdate> updates = [];
    static readonly HashSet<ViewNode> mounted = [];
    static readonly List<ViewNode> ticking = [];
    static readonly List<Batch> batches = [];
    static readonly List<(BatchStore Store, Scissor? Scissor)> draws = [];
    static readonly Dictionary<StoreKey, BatchStore> stores = [];
    static readonly List<HitRegion> regions = [];
    static readonly List<Deferred>[] layers = [ [], [], [], [], [], ];
    static readonly Stopwatch clock = Stopwatch.StartNew();

    static readonly Stack<(ViewNode View, ContextNode Context)> previousRoots = [];

    static ViewNode root;
    static ContextNode rootContext = new(null, "root");
    static bool compositionDirty = true;
    static volatile bool eventsPending;
    static double lastTick;
    static int order;
    static Timer tickTimer;

    /// <summary>
    /// Get the number of draw calls of the last composition.
    /// </summary>
    public static int DrawCalls => draws.Count;

    /// <summary>
    /// Get the number of different shader programs in use.
    /// </summary>
    public static int ShaderCount => CanonicalShader.Count;

    /// <summary>
    /// Get the number of times a Paint function ran.
    /// </summary>
    public static int PaintCount { get; private set; }

    internal static ViewNode Root => root;
    internal static ContextNode RootContext => rootContext;
    internal static int CompositionId { get; private set; }
    internal static IReadOnlyList<HitRegion> Regions => regions;

    internal static void PushRoot(ViewNode view)
    {
        if (root is not null)
            previousRoots.Push((root, rootContext));

        root = view;
        rootContext = new ContextNode(null, "root");
        FitRoot();
        MarkComposition();
    }

    internal static void ReplaceRoot(ViewNode view)
    {
        root = view;
        FitRoot();
        MarkComposition();
    }

    internal static void PopRoot()
    {
        if (previousRoots.Count == 0)
            return;

        root.Unload();
        (root, rootContext) = previousRoots.Pop();
        FitRoot();
        MarkComposition();
    }

    /// <summary>
    /// Give the root view the size of the window.
    /// </summary>
    internal static void FitRoot()
    {
        if (root is null || !Window.IsOpen)
            return;

        var view = (View)(object)root;
        if (view.Width != Window.Width)
            view.Width = Window.Width;
        if (view.Height != Window.Height)
            view.Height = Window.Height;
    }

    internal static void Close()
    {
        root?.Unload();
        tickTimer?.Dispose();
        tickTimer = null;
    }

    internal static void Initialize()
        => Node.OnEventsPending += () =>
        {
            eventsPending = true;
            RequestFrame();
        };

    internal static void RequestFrame()
    {
        if (Window.IsOpen)
            Window.Invalidate();
    }

    internal static void MarkDirty(ViewNode view)
    {
        lock (dirty)
            dirty.Add(view);
        RequestFrame();
    }

    /// <summary>
    /// Schedule the update of a buffered value for the next frame.
    /// </summary>
    internal static void QueueUpdate(IBufferUpdate update)
    {
        lock (updates)
            updates.Add(update);
        RequestFrame();
    }

    /// <summary>
    /// Get if the rows recorded at a composition are still the ones on the GPU.
    /// </summary>
    internal static bool Composed(int compositionId)
        => compositionId == CompositionId && !compositionDirty;

    internal static void MarkComposition()
    {
        compositionDirty = true;
        RequestFrame();
    }

    internal static void Track(ViewNode view)
    {
        mounted.Add(view);
        if (!view.HasTick)
            return;

        ticking.Add(view);
        UpdateTimer();
    }

    internal static void Untrack(ViewNode view)
    {
        mounted.Remove(view);
        lock (dirty)
            dirty.Remove(view);
        if (ticking.Remove(view))
            UpdateTimer();
    }

    static void UpdateTimer()
    {
        if (ticking.Count == 0)
        {
            tickTimer?.Dispose();
            tickTimer = null;
            return;
        }

        lastTick = clock.Elapsed.TotalSeconds;
        tickTimer ??= new Timer(_ => RequestFrame(), null, 0, 16);
    }

    /// <summary>
    /// Report the failure of a lifecycle task, when it has one.
    /// </summary>
    internal static void Observe(Task task, ViewNode view, string name)
    {
        task?.ContinueWith(
            t => Report($"{view.GetType().Name}.{name}", t.Exception?.GetBaseException()),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    internal static void Report(string source, Exception ex)
        => Console.Error.WriteLine($"[Pamella] {source}: {ex}");

    /// <summary>
    /// Run a complete frame. Called on the render phase of the window.
    /// </summary>
    internal static void Frame()
    {
        UiContext.Drain();
        HotReload.ApplyPending();

        if (root is not null && !root.Mounted)
            Guard(root, () => root.Mount(rootContext));

        EvaluateEvents();
        RunTicks();
        RunPaints();
        RunUpdates();

        if (compositionDirty)
        {
            Compose();
            HotReload.FinishPending();
        }

        DrawAll();
    }

    static void EvaluateEvents()
    {
        if (!eventsPending)
            return;

        eventsPending = false;
        foreach (var view in mounted.ToArray())
            view.EvaluateEvents();
    }

    static void RunTicks()
    {
        if (ticking.Count == 0)
            return;

        var now = clock.Elapsed.TotalSeconds;
        var dt = (float)(now - lastTick);
        lastTick = now;
        foreach (var view in ticking.ToArray())
            Guard(view, () => view.CallTick(dt));
    }

    internal static void Guard(ViewNode view, Action action)
    {
        var previous = ViewNode.Owner;
        ViewNode.Owner = view;
        try { action(); }
        catch (Exception ex) { Report(view.GetType().Name, ex); }
        finally { ViewNode.Owner = previous; }
    }

    static void RunPaints()
    {
        for (int round = 0; round < maxPaintRounds; round++)
        {
            ViewNode[] views;
            lock (dirty)
            {
                if (dirty.Count == 0)
                    return;

                views = [ ..dirty ];
                dirty.Clear();
            }

            foreach (var view in views)
            {
                if (!view.Mounted)
                    continue;

                PaintCount++;
                Guard(view, view.Repaint);
            }
        }

        RequestFrame();
    }

    static void RunUpdates()
    {
        IBufferUpdate[] pending;
        lock (updates)
        {
            if (updates.Count == 0)
                return;

            pending = [ ..updates ];
            updates.Clear();
        }

        foreach (var update in pending)
            Guard(update.View, update.Update);
    }

    /// <summary>
    /// Update the rows and the region of a view after its size changed, composing again only when a
    /// text or a canvas draw depends on the size.
    /// </summary>
    internal static void Resize(ViewNode view)
    {
        if (!Composed(view.ComposedAt) || view.ComposedShifts || view.Region >= regions.Count || regions[view.Region].View != view)
        {
            MarkComposition();
            return;
        }

        var area = new Area(view.ComposedX, view.ComposedY, view.WidthValue, view.HeightValue);
        regions[view.Region] = regions[view.Region] with { Area = area };
        foreach (var row in view.Rows)
            row.Store.WriteView(row.Row, area.X + area.Width / 2, area.Y + area.Height / 2, area.Width, area.Height);
        RequestFrame();
    }

    /// <summary>
    /// Show or hide the rows of a view and of its children after its condition changed.
    /// </summary>
    internal static void Conceal(ViewNode view)
    {
        if (!Composed(view.ComposedAt))
            return;

        Conceal(view, (view.ParentNode?.Concealed ?? false) || !view.Shown);
    }

    static void Conceal(ViewNode view, bool hidden)
    {
        view.Concealed = hidden;
        foreach (var row in view.Rows)
            row.Store.Show(row, !hidden && (row.Draw?.Shown ?? true));

        foreach (var op in view.PaintOps.Ops)
            if (op.Kind == PaintOpKind.Child && op.Child.ComposedAt == view.ComposedAt)
                Conceal(op.Child, hidden || !op.Child.Shown);
    }

    /// <summary>
    /// Turn the paint lists into ordered batches.
    /// </summary>
    static void Compose()
    {
        compositionDirty = false;
        CompositionId++;
        batches.Clear();
        regions.Clear();
        order = 0;

        if (root is not null)
        {
            if (root.Mounted && !root.Painted)
                Guard(root, root.Repaint);
            Emit(root, root.LocalXValue, root.LocalYValue, null, !root.Shown);

            foreach (var layer in layers)
            {
                for (int i = 0; i < layer.Count; i++)
                    Emit(layer[i].View, layer[i].X, layer[i].Y, null, layer[i].Hidden);
                layer.Clear();
            }
        }

        Upload();
    }

    static void Emit(ViewNode view, float x, float y, Scissor? scissor, bool hidden)
    {
        view.ComposedAt = CompositionId;
        view.Concealed = hidden;
        view.Rows.Clear();
        float offsetX = 0, offsetY = 0;
        var own = new Area(x, y, view.WidthValue, view.HeightValue);
        view.Region = regions.Count;
        view.ComposedX = x;
        view.ComposedY = y;
        view.ComposedShifts = false;
        regions.Add(new HitRegion(view, own, scissor));

        foreach (var op in view.PaintOps.Ops)
        {
            switch (op.Kind)
            {
                case PaintOpKind.Draw:
                    var shifts = op.Corner || op.Text is not null;
                    view.ComposedShifts |= shifts;
                    var floats = shifts ? Shifted(op.Floats, op.Shift(own.Width, own.Height)) : op.Floats;
                    AddInstance(op.Shader, op.Polygon, floats, op.Textures, own, scissor, view, null, hidden);
                    break;

                case PaintOpKind.Buffered:
                    AddBuffered(op.Buffer, own, scissor, view, hidden);
                    break;

                case PaintOpKind.Clip:
                    var area = Scissor.From(op.Area.Move(x, y)).Area;
                    if (scissor is Scissor current)
                        area = area.Intersect(current.Area);
                    scissor = Scissor.From(area);
                    break;

                case PaintOpKind.Offset:
                    offsetX = op.Area.X;
                    offsetY = op.Area.Y;
                    break;

                case PaintOpKind.Child:
                    var child = op.Child;
                    child.ParentOffsetX = offsetX;
                    child.ParentOffsetY = offsetY;
                    var childX = x + offsetX + child.LocalXValue;
                    var childY = y + offsetY + child.LocalYValue;
                    var childHidden = hidden || !child.Shown;
                    if (child.ViewLayer > view.ViewLayer)
                        layers[(int)child.ViewLayer].Add(new Deferred(child, childX, childY, childHidden));
                    else
                    {
                        child.ViewLayer = view.ViewLayer;
                        Emit(child, childX, childY, scissor, childHidden);
                    }
                    break;
            }
        }
    }

    static void AddBuffered(BufferedDraw draw, Area own, Scissor? scissor, ViewNode view, bool hidden)
    {
        draw.ComposedAt = CompositionId;
        draw.Rows.Clear();
        hidden |= !draw.Shown;
        if (draw.Definition is null)
            return;

        if (draw.Shape is Polygon polygon)
        {
            AddInstance(draw.Definition, polygon, draw.Floats, draw.Textures, own, scissor, view, draw, hidden);
            return;
        }

        var text = (TextRun)draw.Shape;
        view.ComposedShifts = true;
        var (originX, originY) = text.Origin(own.Width, own.Height);
        foreach (var glyph in text.Glyphs)
            AddInstance(draw.Definition, glyph.Polygon, Shifted(draw.Floats, (originX + glyph.X, originY + glyph.Y)),
                draw.Textures, own, scissor, view, draw, hidden);
    }

    static float[] Shifted(float[] floats, (float X, float Y) shift)
        => [ ..floats, shift.X, shift.Y ];

    static void AddInstance(ShaderDefinition definition, Polygon polygon, float[] floats, object[] textures, Area own,
        Scissor? scissor, ViewNode view, BufferedDraw draw, bool hidden)
    {
        var area = own;
        if (scissor is Scissor limit && !area.IsEmpty && area.Intersect(limit.Area).IsEmpty)
            return;

        CanonicalShader shader;
        try { shader = definition.Resolve(polygon, textures); }
        catch (Exception ex)
        {
            Report(view.GetType().Name, ex);
            return;
        }

        var batch = FindBatch(shader, polygon, scissor, textures, area);
        if (batch is null)
        {
            batch = new Batch(shader, polygon, scissor, textures, floats.Length + ShaderDefinition.ViewFloats)
            {
                Definition = definition
            };
            batches.Add(batch);
        }

        batch.Add(floats, own, ++order, view, draw, hidden);
    }

    /// <summary>
    /// Find a batch that can receive a draw without passing over anything it overlaps.
    /// </summary>
    static Batch FindBatch(CanonicalShader shader, Polygon polygon, Scissor? scissor, object[] textures, Area area)
    {
        var last = Math.Max(0, batches.Count - searchLimit);
        for (int i = batches.Count - 1; i >= last; i--)
        {
            var batch = batches[i];
            if (batch.Matches(shader, polygon, scissor, textures))
                return batch;

            if (batch.Overlaps(area))
                return null;
        }

        return null;
    }

    static void Upload()
    {
        draws.Clear();
        foreach (var store in stores.Values)
            store.IdleFrames++;

        var depthScale = 1000f / (order + 1);
        var usage = new Dictionary<(CanonicalShader, Polygon, string), int>();
        foreach (var batch in batches)
        {
            var textures = string.Join(',', batch.Textures.Select(t => t.GetHashCode()));
            usage.TryGetValue((batch.Shader, batch.Polygon, textures), out var index);
            usage[(batch.Shader, batch.Polygon, textures)] = index + 1;

            var key = new StoreKey(batch.Shader, batch.Polygon, index, textures);
            if (!stores.TryGetValue(key, out var store))
                stores[key] = store = new BatchStore(
                    batch.Shader, batch.Polygon, batch.Textures, batch.Definition.TextureSlots);

            store.IdleFrames = 0;
            store.Upload(batch, depthScale);
            draws.Add((store, batch.Scissor));
            Record(store, batch, depthScale);
        }

        foreach (var (key, store) in stores.Where(s => s.Value.IdleFrames > idleLimit).ToArray())
        {
            store.Dispose();
            stores.Remove(key);
        }
    }

    /// <summary>
    /// Store on each view and buffered draw the rows it got on a store.
    /// </summary>
    static void Record(BatchStore store, Batch batch, float depthScale)
    {
        var data = batch.Data;
        var stride = batch.Stride;
        for (int i = 0; i < batch.Count; i++)
        {
            var (view, draw, _) = batch.Owners[i];
            var row = new BufferRow(store, i, data[i * stride + stride - 1] * depthScale, draw);
            view.Rows.Add(row);
            draw?.Rows.Add(row);
        }
    }

    static void DrawAll()
    {
        foreach (var (store, scissor) in draws)
        {
            if (scissor?.OnScreen() is Scissor area)
            {
                Window.ScissorTest = true;
                Window.ScissorPoint = (area.X, area.Y);
                Window.ScissorSize = (area.Width, area.Height);
            }
            else Window.ScissorTest = false;

            store.Draw();
        }

        Window.ScissorTest = false;
    }

    /// <summary>
    /// Forget the batches of the code that was replaced by a hot reload.
    /// </summary>
    internal static void ResetShaders()
    {
        foreach (var store in stores.Values)
            store.Dispose();
        stores.Clear();
        draws.Clear();
        batches.Clear();
        ShaderDefinition.Clear();
        CanonicalShader.Clear();
        BufferCompiler.Clear();
        compositionDirty = true;
    }
}
