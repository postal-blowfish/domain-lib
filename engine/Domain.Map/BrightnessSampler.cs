using System;
using System.Collections.Generic;

namespace Domain.Map;

/// <summary>
/// Measures how bright the map image is inside each cell, for the editor's auto-read. Works on raw RGB
/// bytes (3 per pixel, rows top to bottom), so it needs no image library.
/// </summary>
public static class BrightnessSampler
{
    /// <summary>
    /// Average brightness (0 = black, 1 = white) of a grid of points inside each cell's inner circle.
    /// Cells with no sample points on the image are left out.
    /// </summary>
    public static Dictionary<HexCoord, double> Sample(byte[] rgb, int width, int height, HexLayout layout, int samplesPerAxis = 7)
    {
        if (rgb.Length < width * height * 3) throw new MapException("Image data is shorter than width x height x 3.");
        var result = new Dictionary<HexCoord, double>();
        double reach = Math.Sqrt(3) / 2 * layout.Size * 0.75;   // stay well inside the hex
        foreach (var cell in layout.AllCells())
        {
            var c = layout.CenterOf(cell);
            double sum = 0;
            int count = 0;
            for (int i = 0; i < samplesPerAxis; i++)
            {
                for (int j = 0; j < samplesPerAxis; j++)
                {
                    double dx = (2.0 * i / (samplesPerAxis - 1) - 1) * reach;
                    double dy = (2.0 * j / (samplesPerAxis - 1) - 1) * reach;
                    if (dx * dx + dy * dy > reach * reach) continue;
                    int x = (int)Math.Round(c.X + dx), y = (int)Math.Round(c.Y + dy);
                    if (x < 0 || y < 0 || x >= width || y >= height) continue;
                    int k = (y * width + x) * 3;
                    sum += (0.299 * rgb[k] + 0.587 * rgb[k + 1] + 0.114 * rgb[k + 2]) / 255.0;
                    count++;
                }
            }
            if (count > 0) result[cell] = sum / count;
        }
        return result;
    }
}
