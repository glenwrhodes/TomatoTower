namespace TomatoTower.Core;

/// <summary>One block, in the tower area's coordinates (origin top-left, y grows downward).</summary>
public readonly record struct BlockRect(double X, double Y, double Width, double Height);

/// <summary>Where each block of the tower goes. Blocks stack from the bottom of the area,
/// each nudged sideways by a fixed pattern so the stack looks hand-built (the same count
/// always gives the same tower). If the stack would be taller than the area, every block
/// shrinks evenly so the whole tower still fits.</summary>
public static class TowerLayout
{
    public const double BlockHeight = 40;
    public const double Gap = 4;
    public const double WidthFraction = 0.72;

    /// <summary>Sideways nudges, as fractions of the area width, repeating every 8 blocks.</summary>
    static readonly double[] Nudges = [0, 0.035, -0.025, 0.02, -0.04, 0.03, -0.01, 0.015];

    /// <param name="blockHeight">Full-size block height; the gap between blocks scales with it
    /// (the mini window's tiny tower uses small blocks).</param>
    public static IReadOnlyList<BlockRect> Compute(int count, double areaWidth, double areaHeight,
                                                   double blockHeight = BlockHeight)
    {
        if (count <= 0 || areaWidth <= 0 || areaHeight <= 0 || blockHeight <= 0) return [];

        double gap = blockHeight * (Gap / BlockHeight);
        double naturalHeight = count * blockHeight + (count - 1) * gap;
        if (naturalHeight > areaHeight)
        {
            double scale = areaHeight / naturalHeight;
            blockHeight *= scale;
            gap *= scale;
        }

        double width = areaWidth * WidthFraction;
        double centredX = (areaWidth - width) / 2;
        var blocks = new BlockRect[count];
        for (int i = 0; i < count; i++)
        {
            double x = centredX + Nudges[i % Nudges.Length] * areaWidth;
            double y = areaHeight - (i + 1) * blockHeight - i * gap;
            blocks[i] = new BlockRect(x, y, width, blockHeight);
        }
        return blocks;
    }
}
