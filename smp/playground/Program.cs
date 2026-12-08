App.Run<Home>(app =>
{
    app.Title = "Pamella playground";
    app.Size = (800, 600);
});

public interface Home : View
{
    void Tick(float dt)
    {
        Invalidate();
    }

    void Design()
    {
        var background = shader(() =>
        {
            place();
            var u = 2 * rx / vh;
            var v = 2 * ry / vh;
            var u2 = u * u;
            var u4 = u2 * u2;
            var thick = 0.01f + 0.001f * u4 * u4;

            vec3 total = vec(0f, 0f, 0f);
            for (var layer = 0f; layer < 1f; layer += 0.1f)
            {
                var amp = 0.25f + 0.25f * sin(t + layer) * (1 - layer);
                var phase = t * (1 - layer);
                var wave = v + amp * sin(2 * (u - phase));
                var bright = smoothstep(0f, 1f, 1 - abs(wave) / thick);

                var h = 0.5f * u + layer - 0.5f * t;
                var hue = vec(
                    0.5f + 0.5f * cos(6.28 * (h + 0.1f)),
                    0.5f + 0.5f * cos(6.28 * (h + 0.4f)),
                    0.5f + 0.5f * cos(6.28 * (h + 0.5f)));
                total += bright * hue;
            }

            color = vec(total, 1f);
            fill();
        });

        Show(() => background(Shapes.Rect));

        var style = shader(() =>
        {
            var nx = rx / (vw / 2);
            var ny = ry / (vh / 2);

            var tint = mix(vec(0.95f, 0.35f, 0.55f), vec(0.45f, 0.3f, 0.95f), (nx + 1) / 2);
            var shade = 0.75f + 0.25f * (ny + 1) / 2;
            var gloss = 0.25f * smoothstep(0.1f, 0.9f, ny);
            var sweep = fract(0.35f * t) * 3f - 1.5f;
            var shine = 0.35f * smoothstep(0.25f, 0f, abs(nx + 0.4f * ny - sweep));
            var rim = 0.3f * smoothstep(0.8f, 1f, max(abs(nx), abs(ny)));

            var light = gloss + shine + rim;
            color = vec(tint * shade + vec(light, light, light), 1f);
        });

        var clickeffect = shader((val f) =>
        {
            rif(f < 1, () =>
            {
                color *= (1.25f, 1.25f, 1.25f, 1f);
            });
        });

        var hovereffect = shader((val f) =>
        {
            var m = min(max(2 * (f - .5f), 0), 1f);
            var force = 1f + mix(0f, 0.12f, 4 * m);
            scale(force);
        });

        var bt = view(ctx =>
            Card(
                width: 100, 
                height: 60, 
                x: 400, 
                y: 300, 
                radius: 0.25f,
                style: style,
                clickEffect: clickeffect,
                hoverEffect: hovereffect
            )
        );

        Show(() => bt());
    }
}