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
            place();
            color = (.2f, .4f, .9f, 1f);
            fill();
        });

        Show(() => background(Shapes.Rect));
    }
}
```

The root view has the size of the window, so the background covers it. Run with `dotnet run` and edit the code while the app is open: hot reload applies the change and keeps the state. No `using` is needed, Pamella adds them.

### Place the drawing on the view

```cs
public interface Gauge : View
{
    [Default(200f)] new float Width { get; set; }
    [Default(20f)] new float Height { get; set; }
    float Fraction { get; set; }

    void Design()
    {
        var bar = shader((val fraction) =>
        {
            place();
            var filled = step(rx, vw * (fraction - .5f));
            color = mix((.2f, .2f, .2f, 1f), (0f, .6f, 1f, 1f), filled);
            fill();
        });

        Show(() => bar(Shapes.Rect, Fraction));
    }
}
```

Every view has a position and a size: `Gauge(x: 20, y: 20, width: 300, fraction: .4f)`. Redeclare `Width` or `Height` with `new` to give them a default. The shapes go from (-1, -1) to (1, 1), and the shader decides where they go:

| inside a shader | does |
|---|---|
| `place()` | moves the points to the center of the view, scales (-1, 1) to its size and applies the zoom of the screen |
| `scale(w, h)` | scales from the center of the view, before or after `place()` |
| `vw`, `vh` | the size of the view |
| `rx`, `ry` | the position of the pixel relative to the center of the view |

Without `place()`, the points stay in pixels of the window. Work in (-1, 1) before it and in pixels after it:

```cs
var spinner = shader(() =>
{
    rotate(t);       // in (-1, 1), around the center of the view
    place();
    scale(.7f);      // in pixels, from the center of the view
    color = (1f, .8f, 0f, 1f);
    fill();
});

Show(() => spinner(Shapes.Circle(6)));
```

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
        var face = shader(Face, Shaders.Fill);   // follows Face, or Fill while it is null
        Show(() => face(Shapes.RoundRect(4), new Vec4(1, 1, 1, 1)));
    }
}
```

Give a shader property its default with `shader(Face, ...)` or `buffered(Face, ...)` instead of assigning it: the view keeps following a bind of the parent, and goes back to the default when the property becomes null.

Each component gets a constructor function with its properties as optional parameters:

```cs
var tag = Tag("new", x: 10, y: 20, width: 60, height: 24, size: 24f);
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
    Shader background = shader(Shaders.Fill)(Shapes.Rect, new Vec4(.2f, .2f, .2f, 1f));

    Show(background);                                // a shader with all its arguments
    Show(Tag("new"));                                // a child
    Show(Items);                                     // many children
    Show(() => Face(Shapes.Ellipse, Accent));        // any code
    Show(Details(), when: () => Expanded);           // only while the condition holds
}
```

The steps draw in this order, and run again only when something they read changes.

### Write text

```cs
var ink = shader((vec4 tint) =>
{
    place();
    color = tint;
    fill();
});

Show(() => ink(text(Title, 18), (1f, 1f, 1f, 1f)));
Show(() => ink(text(Hint, 12, horizontal: Align.Start, vertical: Align.End), Gray));
```

`place()` aligns a text on the view, in the center unless `horizontal:` or `vertical:` say otherwise. The glyphs keep their size in pixels, and `maxWidth:` breaks the lines.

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
    float Margin { get; set; }
    float Inner { get; set; }
    float Radius { get; set; }
    Polygon Shape { get; set; }

    void Design()
    {
        bind(() => Inner == Width - Margin);              // reversible
        bind(() => Shape == Shapes.RoundRect(Radius));    // computed
    }
}
```

```cs
tile.Inner = 100;              // Width becomes 100 + Margin
tile.Radius = 8;               // Shape is computed again on the next read
tile.Shape = Shapes.Rect;      // InvalidOperationException: Shape has no inverse
```

`+`, `-`, `*`, `/` and `-x` are reversed, so the bind goes both ways. Anything else is computed, cached until something it reads changes, and cannot be written. A parent argument replaces the bind: `Tile(shape: Shapes.Rect)`.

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
        var face = shader(Face, Shaders.Fill);
        var border = shader((vec4 borderColor) =>
        {
            place();
            color = borderColor;
            draw(2f);
        });

        Show(() =>
        {
            face(Shapes.Rect, Tint);
            border(Shapes.Rect, (0f, 0f, 0f, 1f));
        });
    }
}
```

`Shader<...>` lists the arguments a shader still needs, with C# types: `Polygon`, `float` and `Vec2` to `Vec4`. `shader(Face)` gives back a form that accepts some of the arguments. Made from a property, it keeps reading the property, also after receiving arguments:

```cs
Glow = shader((vec4 glowColor) => { place(); color = glowColor; fill(); });
Square = shader(Glow)(Shapes.Rect);           // Shader<Vec4>
Badge(face: bind(() => Glow));
```

`Canvas<...>` does the same for `canvas`.

### Let the parent style a part of the shader

```cs
public interface Badge : View
{
    Vec4 Tint { get; set; }
    Shader Transform { get; set; }
    Shader<vec4> Style { get; set; }

    void Design()
    {
        var transform = shader(Transform, () => { });
        var style = shader(Style, (vec4 tint) => color = tint);

        var face = buffered((vec4 tint) =>
        {
            transform();
            place();
            style(tint);
            fill();
        });
        Show(() => face(Shapes.RoundRect(8), Tint));
    }
}
```

```cs
static Shader<vec4> Glass = shader((vec4 tint) => color = (tint.x, tint.y, tint.z, .5f));

Badge(style: bind(() => Glass), transform: shader(() => scale(.8f)));
```

`shader(Style, ...)` reads the property on each call and uses the default while it is null, so a bind from the parent keeps working. A shader typed with shader values, as `Shader<vec4>`, runs inside another shader with the polygon implied, as Radiance does with a render inside a render; `Shader<Vec4>` is still a shader that draws, with the polygon given before. The shader reads nothing from the view other than its shaders: send the values as arguments. Each set of shaders it calls compiles once, views with the same set share a draw call, and a new shader from the parent composes again without a repaint.

### Repaint only what changes

```cs
public interface Light : View
{
    bool On { get; set; }                  // repaints when it changes
    [Untracked] int Toggles { get; set; }  // changes without repainting
}
```

Use `Invalidate()` for changes that are not properties. Moving a view with `LocalX` and `LocalY` or resizing it with `Width` and `Height` does not repaint it.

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
            place();
            color = tint * shade;
            fill();
        });

        Show(() => face(Shapes.Rect, Color, random(0.8f, 1f)), when: () => Visible);
    }
}
```

```cs
cell.Color = new Vec4(1, 0, 0, 1);   // rewrites 4 floats on the GPU: no repaint, no composition
cell.Visible = false;                // hides its rows, keeps its place in the order
```

`random()` keeps its value when `Color` changes. A buffered shader also comes from a ready shader or from a property:

```cs
var fill = buffered(Shaders.Fill);         // BufferedShader<Polygon, Vec4>
var face = buffered(Face, Shaders.Fill);   // follows Face, or Fill while it is null

Show(() => fill(Shape, Color));
Show(() => fill(Badge, Accent));     // one buffered shader, many calls
```

What a change costs:

| change | example | cost |
|---|---|---|
| a value | `Color`, `Hover ? HoverColor : Color` | rewrites its floats |
| the size of the view | `Width`, `Height` | rewrites the floats of the view; composes again if it draws a text or a canvas |
| a shape with values | `Shapes.RoundRect(Radius)` | rewrites its floats |
| a polygon, a text or a texture | `Shapes.Circle(Points)`, `text(Title)` | composes again |
| the shader | `buffered(Face, Shaders.Fill)` | composes again |
| `when:` | `() => Visible` | rewrites the depth of its rows |

`when:` on code, children and shaders that are not buffered runs the steps of the view again instead.

### Animate with the time of the shader

`t` is the time in seconds, so a shader that uses it moves on its own, on the GPU:

```cs
var pulse = buffered(() =>
{
    place();
    scale(1 + 0.05f * sin(4 * t));
    color = (1f, .4f, .6f, 1f);
    fill();
});
```

For a transition that starts on an event, keep its start on a property and use `t - start` in the shader. Each view has its own start, and the event rewrites only the floats on the buffers:

```cs
public interface HoverButton : View
{
    [Private] float From { get; set; }
    [Private] float To { get; set; }
    [Private] float Since { get; set; }

    void Design()
    {
        var face = buffered((val from, val to, val since) =>
        {
            place();
            var k = mix(from, to, clamp((t - since) / 0.2f, 0f, 1f));
            color = mix(vec(.3f, .3f, .3f, 1f), vec(.5f, .3f, .9f, 1f), k);
            fill();
        });
        Show(() => face(Shapes.RoundRect(8), From, To, Since));
    }

    void Behaviour()
    {
        OnMouseEnter += () => Fade(1);
        OnMouseLeave += () => Fade(0);
    }

    void Fade(float to)
    {
        var now = Clock.Shared.Time;   // the same clock as t
        From += (To - From) * Math.Clamp((now - Since) / 0.2f, 0f, 1f);
        To = to;
        Since = now;
    }

    void Tick(float dt) { }            // keeps the frames coming
}
```

`Fade` starts from where the transition is, so leaving in the middle goes back smoothly. Pamella draws a frame only when something changes, so a view whose shader uses `t` needs a `Tick` while it moves. Animate on the shader what is only seen: a position or a size that the mouse uses belongs to the properties.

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
    [Default(80f)] new float Width { get; set; }
    [Default(40f)] new float Height { get; set; }
    Polygon Shape { get; set; }

    void Design()
    {
        bind(() => Shape == Shapes.RoundRect(10));
        var fill = buffered(Shaders.Fill);
        Show(() => fill(Shape, new Vec4(1, 0, 0, 1)));
    }
}
```

Panels of any size share one draw call, and a new `Width` only rewrites floats. `Shapes` has `Rect`, `Ellipse`, `Circle(points)`, `RoundRect(radius)` and `Polygon(points)`, all from (-1, -1) to (1, 1). `shape(...)` creates others with values on the buffers:

```cs
static Shape<float> Diamond = shape(
    (val size) => scale(size),
    Shapes.Circle(4));
```

The function moves the points on the GPU before `place()` and must keep their order.

### Draw children, clip and scroll

```cs
public interface Scroll : View
{
    float ScrollY { get; set; }
    View[] Controls { get; set; }

    void Design()
    {
        Show(() =>
        {
            Clip(0, 0, Width, Height);
            Offset(0, ScrollY);
            Show(Controls);
        });
    }
}
```

The mouse goes to the rectangle of the view, given by its position and its size.

### Zoom the screen

```cs
App.Zoom = 2;                    // every place() scales from the corner of the window
App.Pan = new Vec2(-200, -100);  // and moves after the zoom
```

The mouse is converted back, so the views receive it where they appear.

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

A canvas draws in pixels from the corner of the view.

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

### Pamella 4.0.4

 - ![](https://img.shields.io/badge/bug%20solved-orange) `[Default(0.1f)]` on a `float` property breaks the build: defaults are converted to the type of the property, and a wrong one is reported as PM004 on the attribute.
 - ![](https://img.shields.io/badge/bug%20solved-orange) A shader from `shader(...)` passed to a constructor function, as `Card(style: shader(...))`, throws at runtime.
 - ![](https://img.shields.io/badge/update-blue) The errors of the generator show their line and column.

### Pamella 4.0.3

 - ![](https://img.shields.io/badge/new-green) `shader(Face, Shaders.Fill)` and `buffered(Face, ...)`: a shader property with a default, followed on each call.
 - ![](https://img.shields.io/badge/update-blue) `vx` and `vy` are now `rx` and `ry`, the position relative to the view.
 - ![](https://img.shields.io/badge/update-blue) The README recommends `shader(Face, ...)` for the default of a shader property.

### Pamella 4.0.2

 - ![](https://img.shields.io/badge/new-green) `Shader<vec4>` and the other shader value types: a shader called inside another, with the polygon implied. `Shader` without arguments works the same when only the polygon is missing.
 - ![](https://img.shields.io/badge/new-green) `shader(Style, default)` reads the property on each call and uses the default while it is null.
 - ![](https://img.shields.io/badge/update-blue) `shader(Face)` made from a property keeps reading it, also after receiving arguments.
 - ![](https://img.shields.io/badge/update-blue) The README is shown on the NuGet page.

### Pamella 4.0.1

 - ![](https://img.shields.io/badge/update-blue) A shader property is called inside another shader with `shader(Style)(...)`, with the polygon implied.
 - ![](https://img.shields.io/badge/removed-red) `SubShader`: use `Shader<...>` properties.

### Pamella 4.0.0

 - ![](https://img.shields.io/badge/new-green) Every view has `Width` and `Height`, with `width:` and `height:` on every constructor function; the mouse uses the rectangle of the view.
 - ![](https://img.shields.io/badge/new-green) `place()`, `scale(...)`, `vw`, `vh`, `vx` and `vy` inside shaders: shapes go from (-1, -1) to (1, 1) and `place()` fits them on the view.
 - ![](https://img.shields.io/badge/new-green) `App.Zoom` and `App.Pan` transform the whole screen, and the mouse is converted back.
 - ![](https://img.shields.io/badge/new-green) Shader properties called inside a shader with `shader(Style)(...)`: the parent replaces them, with `bind` or an argument.
 - ![](https://img.shields.io/badge/new-green) `Shapes.Circle(points)` and `Shapes.Polygon(points)`, and `text(...)` aligns on the view with `horizontal:` and `vertical:`.
 - ![](https://img.shields.io/badge/update-blue) Resizing a view rewrites its floats, without repaint or composition.
 - ![](https://img.shields.io/badge/update-blue) `Shaders.Fill` and the canvas call `place()`.
 - ![](https://img.shields.io/badge/update-blue) A shader that fails to compile or reads a property is reported for its view, and the frame goes on.
 - ![](https://img.shields.io/badge/removed-red) `Rect(width, height)`, the `Area` property of views and the bounds of `shape(...)`.
 - ![](https://img.shields.io/badge/removed-red) The size arguments of `Shapes.Rect`, `Shapes.Ellipse` and `Shapes.RoundRect`: the size comes from the view.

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
