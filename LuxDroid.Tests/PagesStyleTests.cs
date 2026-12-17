using System.Text.RegularExpressions;

namespace LuxDroid.Tests;

/// <summary>
/// The pages of the app carry no style: colours, measures and type come from the components of the design system
/// </summary>
public partial class PagesStyleTests
{
    #region Static fields

    /// <summary>
    /// The files of the player, which keep their measures until the player is drawn with the design system, relative
    /// to the folder of the pages
    /// </summary>
    private static readonly string[] s_player = ["Player/PlayerView.cs", "Player/PlayerVolumeRow.cs"];

    #endregion

    #region Public methods

    /// <summary>
    /// No page outside the player sets a colour, a thickness, a measure in pixels of a number or a measure of a view as
    /// a number
    /// </summary>
    [Fact]
    public void PagesSetNoStyle()
    {
        string pages = Path.Combine(SolutionFolder(), "LuxDroid", "Pages");
        List<string> found = new List<string>();

        foreach (string file in Directory.EnumerateFiles(pages, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(pages, file).Replace('\\', '/');
            string[] lines;

            if (s_player.Contains(relative))
                continue;
            lines = File.ReadAllLines(file);
            for (int index = 0; index < lines.Length; index++)
            {
                if (StyleLine().IsMatch(lines[index]))
                    found.Add($"{relative}:{index + 1}: {lines[index].Trim()}");
            }
        }

        Assert.Empty(found);
    }

    #endregion

    #region Private methods

    /// <summary>
    /// The folder of the solution, above the folder of the tests
    /// </summary>
    /// <returns>The folder</returns>
    private static string SolutionFolder()
    {
        DirectoryInfo? folder = new DirectoryInfo(AppContext.BaseDirectory);

        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "LuxDroid.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("LuxDroid.slnx is not above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// A line of style: a colour of its own, a thickness, pixels of a number, or a padding, a margin, a spacing, a size,
    /// a radius or a font size set to a number
    /// </summary>
    /// <returns>The expression</returns>
    [GeneratedRegex(@"Color\.From|new Color\(|\bColors\.|#[0-9A-Fa-f]{6}\b|\bThickness\(|\.Px\(\s*-?[0-9]|\b(Padding|Margin|Spacing|ColumnSpacing|RowSpacing|WidthRequest|HeightRequest|MinimumWidthRequest|MinimumHeightRequest|CornerRadius|StrokeThickness|FontSize)\s*=\s*-?[0-9]")]
    private static partial Regex StyleLine();

    #endregion
}
