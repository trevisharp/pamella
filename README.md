# Pamella

A library to create desktop apps in a beautiful way, rendered on the GPU.

# Table of Contents

 - [Overview](#overview)
 - [How to install](#how-to-install)
 - [Learn by examples](#learn-by-examples)
 - [Versions](#versions)

# Overview

Pamella is a replacement for Windows Forms where everything is drawn on the GPU. It is built over two libraries: [Radiance](https://github.com/trevisharp/radiance), for the OpenGL rendering and the shader DSL, and [Blindness](https://github.com/trevisharp/blindness), for dependency injection, binding, generated nodes and hot reload.

Components are interfaces. A source generator implements them, creates a constructor function for each one and keeps their state across hot reloads. You draw with shaders written in C#, and Pamella batches the calls of all components with the same shader into a few draw calls.

# How to install

```bash
dotnet new console # Create project
dotnet add package Pamella --prerelease # Install Pamella
```

# Learn by examples

### Create your first app

```cs
App.Run<Home>(app =>
{
    app.Title = "My app";
    app.Size = (800, 600);
});

public interface Home : View
{
    void Design()
    {
        var background = shader(() =>
        {
            color = (.2f, .4f, .9f, 1f);
            fill();
        });

        Show(() => background(Rect(200, 100)));
    }
}
```

Pamella adds the global usings for `Radiance`, `Pamella` and the generated components, so no `using` is needed. Run with `dotnet run` and edit the code: hot reload applies the changes and keeps the state of the app.

### Understand the lifecycle

```cs
public interface Profile : View
{
    string Name { get; set; }

    void Design() { }              // resources and Show(...), which records what is drawn
    void Behaviour() { }           // events of this view, runs again on hot reload
    async Task State() { }         // loads data once, never runs again on hot reload
    void Load() { }                // runs when the view enters the tree
    void Tick(float dt) { }        // runs on each frame
    void Unload() { }              // runs when the view leaves the tree
}
```

Every member is optional. Inside `Design`, each `Show` call adds a step to what the view draws, in order: `Show(() => ...)` for code, `Show(child)` for a child view and `Show(shader)` for a `Shader` with all its arguments. The steps only run again when the view is invalidated, and each one takes an optional `when:`.

```cs
void Design()
{
    Shader background = shader(Shaders.Fill)(Rect(80, 40), new Vec4(.2f, .2f, .2f, 1f));
    Show(background);
    Show(Tag("new", face: bind(() => Selected ? SelectedFace : NormalFace)));
}
```

### Create components with constructor functions

```cs
public interface Tag : View
{
    [Required] string Text { get; set; }
    [Default(16f)] float Size { get; set; }
    Shader<Polygon, Vec4> Face { get; set; }
    [Private] int Hovers { get; set; }

    void Design()
    {
        Face ??= Shaders.Fill;

        Show(() => Face(Rect(Size * Text.Length, Size * 2), (1f, 1f, 1f, 1f)));
    }
}
```

Each property becomes an optional parameter of the generated function `Tag(...)`, including the shaders, so a parent can change the look of a child:

```cs
var tag = Tag("new", x: 10, y: 20, size: 24f);
var custom = Tag("hot", face: MyShader);
```

 - `[Required]` makes the parameter mandatory and puts it first.
 - `[Default(value)]` sets the value used when the argument is missing.
 - `[Private]` keeps the property out of the function.

### Bind values from the parent

```cs
public interface Counter : View
{
    int Clicks { get; set; }

    void Design()
    {
        var content = view(ctx => Tag(
            text: bind(() => $"{Clicks} clicks"),
            x: 20, y: 20));

        Show(() => content());
    }

    void Behaviour() => OnMouseDown += button => Clicks++;
}
```

`bind(() => Property)` links the two properties in both ways. Other expressions, like the interpolated string, are computed and flow from the parent to the child.

### Bind values inside the view

```cs
public interface Card : View
{
    [Default(60)] float Width { get; set; }
    [Default(40)] float Height { get; set; }
    Polygon Shape { get; set; }
    string Text { get; set; }
    string Title { get; set; }

    void Design()
    {
        bind(() => Shape == RoundRect(Width, Height));   // computed when read, again only after a change
        bind(() => Text == Title);                       // linked in both ways
    }

    static Polygon RoundRect(float width, float height) => Rect(width, height);
}
```

A `bind(() => A == B)` inside `Design` that is not sent to a view binds a property of the view itself. When `B` is a property, or `+`, `-`, `*` and `/` over properties and constants, the two sides stay linked in both ways. Anything else, like a function call, is computed only when read and again only after a property it read changes, also inside the functions it calls. A pure function that receives the properties is the clearest form. An argument from the parent replaces the bind of the view, and a default value does not.

### Type the shaders

```cs
public interface Badge : View
{
    Shader<Polygon, Vec4> Face { get; set; }
    Vec4 Tint { get; set; }

    void Design()
    {
        Face ??= Shaders.Fill;
        var border = shader((vec4 borderColor) =>
        {
            color = borderColor;
            draw(2f);
        });

        Show(() =>
        {
            Face(Rect(60, 20), Tint);
            border(Rect(60, 20), (0f, 0f, 0f, 1f));
        });
    }
}
```

`Shader<...>` lists the arguments a shader still needs, with the types sent from C#: `Polygon`, `float` and `Vec2` to `Vec4`. Only the shaders a parent can change need a property; the others stay local to `Design`. Assigning a `shader(...)` to a `Shader<...>` checks the arguments when the app runs and throws when they do not match. `shader(Face)` gives back the dynamic form, to fill only some arguments:

```cs
Glow = shader((vec4 glowColor) => { color = glowColor; fill(); });
Square = shader(Glow)(Rect(10, 10));           // Shader<Vec4>
Badge(face: bind(() => Glow));
```

`Canvas<...>` does the same for `canvas`.

### Repaint only what changes

```cs
public interface Light : View
{
    bool On { get; set; }                  // repaints when it changes
    [Untracked] int Toggles { get; set; }  // changes without repainting
}
```

Every property invalidates the view when its value changes, also when it changes by a binding. Use `[Untracked]` for values that are not drawn and `Invalidate()` for changes that are not properties. Moving a view with `LocalX` and `LocalY` does not run the steps again.

### Keep values on the buffers

```cs
public interface Cell : View
{
    Shader<Polygon, Vec4, float> Face { get; set; }
    Vec4 Color { get; set; }
    bool Visible { get; set; }
    bool Expanded { get; set; }

    void Design()
    {
        Face ??= shader((vec4 cellColor, val shade) =>
        {
            color = cellColor * shade;
            fill();
        });

        var face = buffered(() => Face);
        Show(() => face(Rect(30, 30), Color, random(0.8f, 1f)), when: () => Visible);
        Show(Details(), when: () => Expanded);
    }
}
```

`buffered(...)` turns a shader into a `BufferedShader`, whose calls inside `Show(() => ...)` keep their values on the GPU buffers. Each argument is evaluated alone and only when a property it reads changes: a new `Color` rewrites only its position on the buffer, without running the steps and without composing the screen again, and `random()` keeps its value. Changing the shader, the polygon or a texture composes the screen again, still without running the steps.

A buffered shader comes from a shader, from a function that reads one, or from a new shader, with its types inferred:

```cs
var fill = buffered(Shaders.Fill);              // BufferedShader<Polygon, Vec4>
var face = buffered(() => Face);                // follows Face, also when a bind replaces it
var glow = buffered((vec4 tint, val intensity) =>
{
    color = tint * intensity;
    fill();
});                                             // BufferedShader<Polygon, vec4, val>

Show(() => glow(Shape, Color, Intensity));
Show(() => glow(BadgeShape, AccentColor, 1f));
```

A new shader takes the polygon first and up to six values. Its calls receive `float` and `Vec2` to `Vec4`, converted to `val` and `vec2` to `vec4`. One buffered shader serves many `Show` calls, and each keeps its own values, condition and rows.

`when:` shows or hides a step by its depth, keeping its place in the paint order. A hidden step does not receive events, and a hidden `Show(() => ...)` draws the current state when it comes back.

```cs
void Design()
{
    shared("selection", () => Selected);    // every Cell with this key has the same Selected
    shared(() => Row, () => Hover);          // the Cells with the same Row share Hover
    Show(() => face(Rect(30, 30), Hover || Selected ? HoverColor : Color, 1f));
}
```

`shared(key, () => Property)` makes the views of the same type with the same key use one value for the property: changing it on one view changes it on all, also in events and in `Behaviour`. The key is a value, or a function whose result defines the group.

What each part of a buffered call costs when it changes:

| argument | example | when it changes |
|---|---|---|
| property, or expression over properties | `Color`, `Hover ? HoverColor : Color` | rewrites its floats on the buffer |
| constant | `1f`, `new Vec4(1, 0, 0, 1)` | written once |
| `random()`, `random(min, max)` | `random(0.8f, 1f)` | written once for each view |
| shape from `Shapes` or `shape(...)` | `Shapes.RoundRect(Width, Height, Radius)` | rewrites its floats; composes again only when it grows past the area it had |
| polygon or text | `Rect(30, 30)`, `text(Title)` | composes again, without running the steps |
| texture | `Image` | composes again, without running the steps |
| the shader | `buffered(() => Face)` | composes again, without running the steps |
| `when:` | `() => Visible` | rewrites the depth of its rows |

An argument can call functions and read properties of other views; every property it reads is followed. `dynamic` values and tuple literals cannot be used inside the expression.

### Draw shapes that share a batch

```cs
public interface Panel : View
{
    [Default(80)] float Width { get; set; }
    [Default(40)] float Height { get; set; }
    [Default(10)] float Radius { get; set; }
    Polygon Shape { get; set; }

    void Design()
    {
        bind(() => Shape == Shapes.RoundRect(Width, Height, Radius));
        var fill = buffered(Shaders.Fill);
        Show(() => fill(Shape, new Vec4(1, 0, 0, 1)));
    }
}
```

`Shapes.Rect`, `Shapes.Ellipse` and `Shapes.RoundRect` move the points of a shared geometry on the GPU, with their corner on the origin of the view, like `Rect`. Panels of any size share one draw call, and a new `Width` only rewrites floats. `shape(...)` creates others from a geometry, the code that moves its points and its bounds on the CPU, used by events and clipping:

```cs
static Shape<float> Diamond = shape(
    (val size) => { var p = pos; pos = vec(p.x * size, p.y * size, p.z); },
    Polygons.Ellipse(1, 1, 4),
    size => new Area(-size, -size, 2 * size, 2 * size));
```

The code must keep the order of the points, so the geometry is filled the same way.

### Draw children, clip and scroll

```cs
public interface Scroll : View
{
    float ScrollY { get; set; }
    View[] Controls { get; set; }

    Area Area => new(0, 0, 200, 300);

    void Design()
    {
        Show(() =>
        {
            Clip(0, 0, 200, 300);
            Offset(0, ScrollY);
            Show(Controls);
        });
    }
}
```

The order of the `Show` calls is the order on the screen. `Area` sets the region that receives the mouse; without it, Pamella uses the bounds of what the view draws.

### Draw with a canvas

```cs
public interface Chart : View
{
    void Design()
    {
        var art = canvas((Graphics g, float size) =>
        {
            g.FillRectangle(new Vec4(1, 1, 0, 1), 0, 0, size, size);
            g.FillEllipse(new Vec4(0, 1, 1, 1), 40, 0, size, size);
            g.DrawLine(new Vec4(1, 0, 1, 1), 2, 0, 0, 80, 40);
            g.DrawString("Hello", 24, new Vec4(1, 1, 1, 1), 0, 60);
        });

        Show(() => art(30f));
    }
}
```

A cached canvas cannot capture variables: send the values as arguments.

### Handle events

```cs
public interface Field : View
{
    string Text { get; set; }

    void Behaviour()
    {
        OnMouseDown += button => Focus(this);
        OnTextInput += text => Text += text;
        OnKeyDown += (key, modifier) =>
        {
            if (key == Input.Backspace && Text.Length > 0)
                Text = Text[..^1];
        };
    }
}
```

Mouse events go to the view in front of the cursor and bubble to the parents until `StopPropagation()` is called. Keyboard events go to the focused view, and Tab moves the focus.

# Versions

### Pamella 3.2.0

 - ![](https://img.shields.io/badge/new-green) `buffered(...)` creates a `BufferedShader` from a shader, a function that reads one, or a new shader with inferred types.
 - ![](https://img.shields.io/badge/new-green) `Show(...)` registers children, shaders, code and buffered calls, each with an optional `when:`.
 - ![](https://img.shields.io/badge/update-blue) A buffered draw hidden by `when:` no longer receives events.
 - ![](https://img.shields.io/badge/update-blue) `Paint(...)` and `buffer(...)` are obsolete; use `Show(...)` and `buffered(...)`.

### Pamella 3.1.0

 - ![](https://img.shields.io/badge/new-green) `Paint(() => buffer(shader, ...))` keeps shader values on the buffers and updates only what changed, without `Paint` or composition.
 - ![](https://img.shields.io/badge/new-green) `when:` on `Paint` to show or hide a buffered draw or a child view, and `random()`.
 - ![](https://img.shields.io/badge/new-green) `shared(key, () => Property)` shares a property among the views of a type with the same key.
 - ![](https://img.shields.io/badge/new-green) `bind(() => A == B)` inside `Design` binds a property of the view, computed with cache or linked in both ways.
 - ![](https://img.shields.io/badge/new-green) `Shapes.Rect`, `Shapes.Ellipse`, `Shapes.RoundRect` and `shape(...)`: shapes of any size share a batch and resize on the buffers.
 - ![](https://img.shields.io/badge/new-green) `Paint(child)` and `Paint(shader)` inside Design, and every `Paint` in Design adds a step in order.
 - ![](https://img.shields.io/badge/update-blue) Shader arguments are checked when they are filled.

### Pamella 3.0

 - ![](https://img.shields.io/badge/update-blue) Recreate Pamella over Radiance 4.0 and Blindness 4.0, targeting net11.0.
 - ![](https://img.shields.io/badge/new-green) Components as interfaces with Design, Behaviour, State, Load, Tick and Unload.
 - ![](https://img.shields.io/badge/new-green) Paint registered inside Design with `Paint(() => ...)`.
 - ![](https://img.shields.io/badge/new-green) Generated constructor functions with optional parameters, bind arguments, Required, Default and Private.
 - ![](https://img.shields.io/badge/new-green) Shaders with the position of the view, reused by their GLSL and batched across components.
 - ![](https://img.shields.io/badge/new-green) Automatic invalidation of changed properties, with Untracked to opt out.
 - ![](https://img.shields.io/badge/new-green) Typed `Shader<...>` and `Canvas<...>` with checked conversion, and ready shaders in `Shaders`.
 - ![](https://img.shields.io/badge/new-green) Text with `text()`, line breaks and bounds, sharing glyph buffers between all texts.
 - ![](https://img.shields.io/badge/new-green) Generated components inside referenced libraries.
 - ![](https://img.shields.io/badge/new-green) Canvas with Graphics, sub views, Clip, Offset and Area.
 - ![](https://img.shields.io/badge/new-green) Mouse and keyboard routing with bubbling, capture and focus.
 - ![](https://img.shields.io/badge/new-green) Hot reload that keeps the state of the components.
 - ![](https://img.shields.io/badge/removed-red) Stop using Stately lib.
 - ![](https://img.shields.io/badge/removed-red) Remove many structures used of old pamella version.

### Pamella 1.7

- ![](https://img.shields.io/badge/new-green) The implementation of provider for other plataforms is more easyer now.
- ![](https://img.shields.io/badge/new-green) Image drawing in screen.
- ![](https://img.shields.io/badge/new-green) Add Subview-system.
- ![](https://img.shields.io/badge/new-green) Add view protected methods to make works more easyer.
- ![](https://img.shields.io/badge/new-green) Add a container object that a collection of views to create screens more faster.
- ![](https://img.shields.io/badge/new-green) Improve objects initialization alot.
- ![](https://img.shields.io/badge/new-green) Sprite abstratction added for games.
- ![](https://img.shields.io/badge/update-blue) OnRender it is no longer abstract, it is now virtual.
- ![](https://img.shields.io/badge/update-blue) Update version of Stately for version 1.3.
- ![](https://img.shields.io/badge/bug%20solved-orange) Bugs correction.
- ![](https://img.shields.io/badge/bug%20solved-orange) Solve bug of renderization of sub views of sub views.
