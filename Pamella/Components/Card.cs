/* Author:  Leonardo Trevisan Silio
 * Date:    23/11/2026
 */
namespace Pamella;

using static Pamella.Utils;

public interface Card : View
{
    Shader Style { get; set; }
    [Default(0.1f)] float Radius { get; set; }

    void Design()
    {
        var style = shader(Style, () =>
        {
            color = (0.42f, 0.42f, 0.42f, 1);
        });

        var face = buffered((val radius) =>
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
            
            fill();
        });

        Show(() => 
            face(
                Shapes.Circle(), 
                Radius
            )
        );
    }
}