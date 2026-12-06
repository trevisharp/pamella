/* Author:  Leonardo Trevisan Silio
 * Date:    23/11/2026
 */
using System.Text;
using System.Collections.Generic;

using Radiance.Fonts;
using Radiance.Bufferings;

namespace Pamella;

/// <summary>
/// Represents where a text goes inside a view.
/// </summary>
public enum Align
{
    Start,
    Center,
    End
}

/// <summary>
/// Represents a glyph placed on a text, relative to the origin of the text.
/// </summary>
readonly record struct PlacedGlyph(Polygon Polygon, float X, float Y, Area Bounds);

/// <summary>
/// Represents a text as glyphs shared by every text with the same font and size.
/// </summary>
public sealed class TextRun
{
    const int limit = 4096;
    static readonly Dictionary<(char, float, IFont), (Polygon Polygon, Area Bounds)?> shapes = [];

    TextRun(PlacedGlyph[] glyphs, Area bounds, Align horizontal, Align vertical)
    {
        Glyphs = glyphs;
        Bounds = bounds;
        Horizontal = horizontal;
        Vertical = vertical;
    }

    internal PlacedGlyph[] Glyphs { get; }

    /// <summary>
    /// Get where the text goes inside the width of the view.
    /// </summary>
    public Align Horizontal { get; }

    /// <summary>
    /// Get where the text goes inside the height of the view. Start is the top.
    /// </summary>
    public Align Vertical { get; }

    /// <summary>
    /// Get the region of the lines, from the ascender of the first to the descender of the last.
    /// </summary>
    public Area Bounds { get; }

    /// <summary>
    /// Place the glyphs of a text as the font does on a single polygon.
    /// </summary>
    internal static TextRun Create(string text, float size, IFont font, float maxWidth, Align horizontal, Align vertical)
    {
        var placed = new List<PlacedGlyph>();
        var lineHeight = font.LineHeight * size;
        var lines = BreakLines(text, size, font, maxWidth);
        var width = 0f;
        for (int line = 0; line < lines.Count; line++)
        {
            var content = lines[line];
            var baseline = -line * lineHeight;
            var pen = 0f;
            width = System.MathF.Max(width, font.MeasureWidth(content, size));
            for (int i = 0; i < content.Length; i++)
            {
                if (i > 0)
                    pen += font.MeasureWidth(content.Substring(i - 1, 2), size)
                        - font.MeasureWidth(content.Substring(i, 1), size);

                if (GetShape(content[i], size, font) is (Polygon polygon, Area bounds))
                    placed.Add(new PlacedGlyph(polygon, pen, baseline, bounds));
            }
        }

        var ascender = font.Ascender * size;
        var descender = font.Descender * size;
        var bottom = -(lines.Count - 1) * lineHeight + descender;
        return new TextRun([ ..placed ], new Area(0, bottom, width, ascender - bottom), horizontal, vertical);
    }

    /// <summary>
    /// Get the position of the origin of the text relative to the center of a view.
    /// </summary>
    internal (float X, float Y) Origin(float width, float height)
    {
        var x = Horizontal switch
        {
            Align.Start => -width / 2 - Bounds.X,
            Align.End => width / 2 - Bounds.X - Bounds.Width,
            _ => -Bounds.X - Bounds.Width / 2
        };
        var y = Vertical switch
        {
            Align.Start => height / 2 - Bounds.Y - Bounds.Height,
            Align.End => -height / 2 - Bounds.Y,
            _ => -Bounds.Y - Bounds.Height / 2
        };
        return (x, y);
    }

    static List<string> BreakLines(string text, float size, IFont font, float maxWidth)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Split('\n'))
        {
            if (float.IsInfinity(maxWidth) || font.MeasureWidth(paragraph, size) <= maxWidth)
            {
                lines.Add(paragraph.TrimEnd('\r'));
                continue;
            }

            var line = new StringBuilder();
            foreach (var word in paragraph.TrimEnd('\r').Split(' '))
            {
                if (line.Length == 0)
                {
                    line.Append(word);
                    continue;
                }

                var candidate = $"{line} {word}";
                if (font.MeasureWidth(candidate, size) <= maxWidth)
                {
                    line.Clear();
                    line.Append(candidate);
                    continue;
                }

                lines.Add(line.ToString());
                line.Clear();
                line.Append(word);
            }

            lines.Add(line.ToString());
        }

        return lines;
    }

    static (Polygon, Area)? GetShape(char character, float size, IFont font)
    {
        if (shapes.TryGetValue((character, size, font), out var shape))
            return shape;

        if (shapes.Count > limit)
            shapes.Clear();

        var polygon = Polygon.FromText(font, character.ToString(), size);
        shape = polygon.Contours == 0 ? null : (polygon, Geometry.Bounds(polygon));
        shapes[(character, size, font)] = shape;
        return shape;
    }
}
