/* Author:  Leonardo Trevisan Silio
 * Date:    23/11/2026
 */
namespace Pamella;

using static Pamella.Utils;

public interface Card : View
{
    Shader<Polygon> Shader { get; set; }
    [Private] Polygon Shape { get; set; }
    [Default(5)] float Radius { get; set; }
    [Default(60)] new float Width { get; set; }
    [Default(40)] new float Height { get; set; }

    void Design()
    {
        bind(() => Shape == Shapes.RoundRect(Radius));

        var face = buffered(Shader, () =>
        {
            place();
            color = (.6, .6, .6, 1f);
            fill();
        });
        Show(() => face(Shape));
    }
}