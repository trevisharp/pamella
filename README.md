# Pamella

A library to create desktop apps in a beautiful way, rendered on the GPU.

# Table of Contents

 - [Overview](#overview)
 - [How to install](#how-to-install)
 - [Learn by examples](#learn-by-examples)
 - [Versions](#versions)

# Overview

Pamella is a replacement for Windows Forms where everything is drawn on the GPU. It is built over two libraries: [Radiance](https://github.com/trevisharp/radiance), for the OpenGL rendering and the shader DSL, and [Blindness](https://github.com/trevisharp/blindness), for dependency injection, binding, generated nodes and hot reload.

Components are interfaces, drawn with shaders written in C#. Pamella generates a constructor function for each one, keeps their state across hot reloads and batches the draws of all components into a few draw calls.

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

Run with `dotnet run` and edit the code while the app is open: hot reload applies the change and keeps the state. No `using` is needed, Pamella adds them.

### Write a component

```cs
public interface Tag : View
{
    [Required] string Text { get; set; }      // first parameter, mandatory
    [Default(16f)] float Size { get; set; }   // used when the argument is missing
    [Private] int Hovers { get; set; }        // state, not a parameter
    Shader<Polygon, Vec4> Face { get; set; }  // a parent can change the look

    void Design()
    {
        Face ??= Shaders.Fill;
        Show(() => Face(Rect(Size * Text.Length, Size * 2), (1f, 1f, 1f, 1f)));
    }
}
```

Each component gets a constructor function with its properties as optional parameters:

```cs
var tag = Tag("new", x: 10, y: 20, size: 24f);
var custom = Tag("hot", face: MyShader);
```

### Understand the lifecycle

```cs
public interface Profile : View
{
    void Design() { }              // what the view shows, with Show(...)
    void Behaviour() { }           // events, runs again on hot reload
    async Task State() { }         // loads data once, survives hot reload
    void Load() { }                // the view entered the tree
    void Tick(float dt) { }        // each frame
    void Unload() { }              // the view left the tree
}
```

Every member is optional.

### Show what the view draws

```cs
void Design()
{
    Shader background = shader(Shaders.Fill)(Rect(80, 40), new Vec4(.2f, .2f, .2f, 1f));

    Show(background);                                // a shader with all its arguments
    Show(Tag("new"));                                // a child
    Show(Items);                                     // many children
    Show(() => Face(Rect(80, 2), Accent));           // any code
    Show(Details(), when: () => Expanded);           // only while the condition holds
}
```

The steps draw in this order, and run again only when something they read changes.

### Bind values from the parent

```cs
public interface Counter : View
{
    int Clicks { get; set; }

    void Design()
    {
        Show(Tag(text: bind(() => $"{Clicks} clicks"), x: 20, y: 20));
        Show(Tag(text: bind(() => Title)));          // a property: linked in both ways
    }

    void Behaviour() => OnMouseDown += button => Clicks++;
}
```

### Bind values inside the view

```cs
public interface Tile : View
{
    float Width { get; set; }
    float Height { get; set; }
    float Margin { get; set; }
    float Inner { get; set; }
    Polygon Shape { get; set; }

    void Design()
    {
        bind(() => Inner == Width - Margin);                     // reversible
        bind(() => Shape == Shapes.RoundRect(Width, Height, 8)); // computed
    }
}
```

```cs
tile.Inner = 100;            // Width becomes 100 + Margin
tile.Width = 200;            // Shape is computed again on the next read
tile.Shape = Rect(10, 10);   // InvalidOperationException: Shape has no inverse
```

`+`, `-`, `*`, `/` and `-x` are reversed, so the bind goes both ways. Anything else is computed, cached until something it reads changes, and cannot be written. A parent argument replaces the bind: `Tile(shape: Rect(10, 10))`.

### Keep the identity of children

```cs
void Design()
{
    Show(() =>
    {
        foreach (var task in Tasks)
            Show(Row(task.Title, key: task.Id));
    });
}
```

Without `key`, a child made inside a step takes the state of the one that was in its position, and removing the first row moves every state up. With `key`, the state follows the key, when the list changes and on hot reload. Two children with the same key throw an error.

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

`Shader<...>` lists the arguments a shader still needs, with C# types: `Polygon`, `float` and `Vec2` to `Vec4`. `shader(Face)` gives back a form that accepts some of the arguments:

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

Use `Invalidate()` for changes that are not properties. Moving a view with `LocalX` and `LocalY` does not repaint it.

### Keep values on the buffers

```cs
public interface Cell : View
{
    Vec4 Color { get; set; }
    bool Visible { get; set; }

    void Design()
    {
        var face = buffered((vec4 tint, val shade) =>
        {
            color = tint * shade;
            fill();
        });

        Show(() => face(Rect(30, 30), Color, random(0.8f, 1f)), when: () => Visible);
    }
}
```

```cs
cell.Color = new Vec4(1, 0, 0, 1);   // rewrites 4 floats on the GPU: no repaint, no composition
cell.Visible = false;                // hides its rows, keeps its place in the order
```

`random()` keeps its value when `Color` changes. A buffered shader also comes from a ready shader or from a property:

```cs
var fill = buffered(Shaders.Fill);   // BufferedShader<Polygon, Vec4>
var face = buffered(() => Face);     // follows Face, also when a bind replaces it

Show(() => fill(Shape, Color));
Show(() => fill(Badge, Accent));     // one buffered shader, many calls
```

What a change costs:

| change | example | cost |
|---|---|---|
| a value | `Color`, `Hover ? HoverColor : Color` | rewrites its floats |
| a shape from `Shapes` | `Shapes.RoundRect(Width, Height, 8)` | rewrites its floats, composes again if it grows |
| a polygon, a text or a texture | `Rect(30, 30)`, `text(Title)` | composes again |
| the shader | `buffered(() => Face)` | composes again |
| `when:` | `() => Visible` | rewrites the depth of its rows |

`when:` on code, children and shaders that are not buffered runs the steps of the view again instead.

### Share a value between views

```cs
void Design()
{
    shared("selection", () => Selected);    // every Cell has the same Selected
    shared(() => Row, () => Hover);          // the Cells of a Row share Hover
}
```

### Draw shapes that share a batch

```cs
public interface Panel : View
{
    [Default(80)] float Width { get; set; }
    [Default(40)] float Height { get; set; }
    Polygon Shape { get; set; }

    void Design()
    {
        bind(() => Shape == Shapes.RoundRect(Width, Height, 10));
        var fill = buffered(Shaders.Fill);
        Show(() => fill(Shape, new Vec4(1, 0, 0, 1)));
    }
}
```

Panels of any size share one draw call, and a new `Width` only rewrites floats. `shape(...)` creates others:

```cs
static Shape<float> Diamond = shape(
    (val size) => { var p = pos; pos = vec(p.x * size, p.y * size, p.z); },
    Polygons.Ellipse(1, 1, 4),
    size => new Area(-size, -size, 2 * size, 2 * size));
```

The first function moves the points on the GPU and must keep their order. The last one gives the bounds used by events and clipping.

### Draw children, clip and scroll

```cs
public interface Scroll : View
{
    float ScrollY { get; set; }
    View[] Controls { get; set; }

    Area Area => new(0, 0, 200, 300);   // the region that receives the mouse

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

Without `Area`, the mouse uses the bounds of what the view draws.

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

        Show(() => art(30f));   // send values as arguments, a canvas cannot capture variables
    }
}
```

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

The mouse goes to the view in front and bubbles to the parents until `StopPropagation()`. The keyboard goes to the focused view, and Tab moves the focus.

# Versions

### Pamella 3.3.0

 - ![](https://img.shields.io/badge/new-green) `key:` on every constructor function: the state of a child follows its key when a list changes and on hot reload.
 - ![](https://img.shields.io/badge/update-blue) A child declared in Design no longer takes the state of another child, and its State runs.
 - ![](https://img.shields.io/badge/update-blue) A child made again inside a step replaces the previous instance, which leaves the tree.
 - ![](https://img.shields.io/badge/update-blue) Writing to a computed bind throws; binds over `+`, `-`, `*`, `/` and `-x` still go both ways.
 - ![](https://img.shields.io/badge/update-blue) README rewritten around examples.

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
