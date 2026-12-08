/* Author:  Leonardo Trevisan Silio
 * Date:    23/11/2026
 */
namespace Pamella;

using static Pamella.Utils;

public interface Card : View
{
    Shader Style { get; set; }
    Shader<val> ClickEffect { get; set; }
    Shader<val> DownEffect { get; set; }
    Shader<val> HoverEffect { get; set; }
    
    [Default(0.1f)] float Radius { get; set; }
    [Default(0.15f)] float ClickEffectDuration { get; set; }
    bool IsDown { get; set; }
    bool IsHover { get; set; }
    bool IsVisible { get; set; }

    [Private] float ClickEffectStart { get; set; }
    [Private] float HoverEffectStart { get; set; }

    void Load()
    {
        ClickEffectStart = float.MinValue;
        HoverEffectStart = float.MaxValue;
        IsDown = false;
    }

    void Design()
    {
        var style = shader(Style, () =>
        {
            color = (0.42f, 0.42f, 0.42f, 1);
        });

        var clkEffect = shader(ClickEffect, (val f) => { });

        var face = buffered((val radius, val clkStart, val hvStart, val clkDur) =>
        {
            var px = min(2 * radius, 1f);
            var py = min(2 * radius, 1f);
            pos = (
                (1 - px) * sign(pos.x) + px * pos.x,
                (1 - py) * sign(pos.y) + py * pos.y,
                pos.z
            );

            place();

            style();

            HoverEffect(min(1f, t - hvStart));

            ClickEffect((t - clkStart) / clkDur);
            
            fill();
        });

        Show(() => 
            face(
                Shapes.Circle(),
                Radius,
                ClickEffectStart,
                HoverEffectStart,
                ClickEffectDuration
            )
        );
    }

    void Behaviour()
    {
        OnMouseDown += bt =>
        {
            IsDown = true;
        };

        OnMouseUp += bt =>
        {
            if (!IsDown)
                return;
            
            IsDown = false;
            ClickEffectStart = Clock.Shared.Time;
        };

        OnMouseEnter += () =>
        {
            IsHover = true;
            HoverEffectStart = Clock.Shared.Time;
        };

        OnMouseLeave += () =>
        {
            IsHover = false;
            HoverEffectStart = float.MaxValue;
        };

        OnMouseMove += pt =>
        {
            
        };
    }
}