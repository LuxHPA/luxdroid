using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using LuxDroid.Localization;
using LuxDroid.Platform;
using LuxDroid.Playback;
using LuxDroid.Server;
using LuxHPA.Api;
using System.Diagnostics;
using System.Text;
using Path = Microsoft.Maui.Controls.Shapes.Path;

namespace LuxDroid.Pages.Player;

/// <summary>
/// The signal path of the player of the phone in a sheet, as LuxDSP draws it: the state of the phone with its dot, the
/// clipping when there is any, the route from the format of the source to the one of the device, and the steps on a
/// line, the chain of SoX in a band with its engine and its speed, the live values at the right and the details of a
/// step on a tap. The last step is the phone, in place of the device step of LuxDSP: its device and driver, the access,
/// the format, the volume and the underruns. On a driver of Android the volume is the music volume of Android, which
/// takes the place of the volume step of LuxDSP.
/// While open and the app visible it follows the state at most every <see cref="s_period"/>: the views are built once
/// and their texts change in place; they are built again when the steps, their live values or the open details change.
/// </summary>
public sealed class SignalPathSheet : ScrollView
{
    #region Constants

    /// <summary>
    /// The key of the step of the phone
    /// </summary>
    private const string PHONE_KEY = "phone";

    /// <summary>
    /// The drawing of a step with a problem, in a box of 20 by 20
    /// </summary>
    private const string ALERT_DRAWING = "M10 3l7.5 13h-15z M10 8v4 M10 14.2v.1";

    /// <summary>
    /// The drawing of the step of the phone, in a box of 20 by 20
    /// </summary>
    private const string PHONE_DRAWING = "M7.5 2h5a1.5 1.5 0 0 1 1.5 1.5v13a1.5 1.5 0 0 1 -1.5 1.5h-5a1.5 1.5 0 0 1 -1.5 -1.5v-13a1.5 1.5 0 0 1 1.5 -1.5z M9 15.5h2";

    #endregion

    #region Static fields

    /// <summary>
    /// The shortest time between two drawings of the sheet
    /// </summary>
    private static readonly TimeSpan s_period = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The drawings of the steps, in a box of 20 by 20, as in the signal path of LuxDSP
    /// </summary>
    private static readonly Dictionary<SignalPathIcon, string> s_drawings = new Dictionary<SignalPathIcon, string>
    {
        [SignalPathIcon.Source] = "M6 2.5h5.5L15 6v11.5H6z M11.5 2.5V6H15 M8.5 11.5v2 M10.5 10v5 M12.5 11v3",
        [SignalPathIcon.Decode] = "M3 10c1.5-4 3-4 4.5 0s3 4 4.5 0 3-4 4.5 0",
        [SignalPathIcon.Resample] = "M3 13l3-6 3 6 3-6 3 6 M14 4h3v3 M17 4l-3 3",
        [SignalPathIcon.Headroom] = "M4 16h12 M4 7h12 M10 15V9 M8 11l2-2 2 2",
        [SignalPathIcon.Filter] = "M5 3v14 M10 3v14 M15 3v14 M3.2 12a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0 M8.2 6a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0 M13.2 10a1.8 1.8 0 1 0 3.6 0a1.8 1.8 0 1 0 -3.6 0",
        [SignalPathIcon.Quantize] = "M3 15h3v-3h3V9h3V6h3V4h2",
        [SignalPathIcon.Modulate] = "M3 14h2V6h2v8h1V6h1v8h2V6h3v8h1V6h2",
        [SignalPathIcon.Transport] = "M3 10h11 M11 6l4 4-4 4 M17 5v10",
        [SignalPathIcon.Volume] = "M4 8h3l4-3v10l-4-3H4z M14 8c1 1 1 3 0 4",
        [SignalPathIcon.Cpu] = "M5 5h10a2 2 0 0 1 2 2v6a2 2 0 0 1 -2 2h-10a2 2 0 0 1 -2 -2v-6a2 2 0 0 1 2 -2z M7 9h6 M7 12h3",
        [SignalPathIcon.Gpu] = "M4.5 6h11a1.5 1.5 0 0 1 1.5 1.5v5a1.5 1.5 0 0 1 -1.5 1.5h-11a1.5 1.5 0 0 1 -1.5 -1.5v-5a1.5 1.5 0 0 1 1.5 -1.5z M6 6V4 M10 6V4 M14 6V4 M6 16v-2 M10 16v-2 M14 16v-2",
    };

    #endregion

    #region Class fields

    /// <summary>
    /// LuxDSP as the phone sees it
    /// </summary>
    private readonly PhoneServer _server;

    /// <summary>
    /// The host of the player of the phone
    /// </summary>
    private readonly LuxDroidHost _host;

    /// <summary>
    /// The state of the phone and of LuxDSP
    /// </summary>
    private readonly PhoneStatus _status;

    /// <summary>
    /// The volume of the phone, followed while the sheet is open
    /// </summary>
    private readonly PhoneVolume _volume;

    /// <summary>
    /// The labels of numbers and rates
    /// </summary>
    private readonly Formats _formats;

    /// <summary>
    /// The texts of the app
    /// </summary>
    private readonly IStringLocalizer<AppTexts> _texts;

    /// <summary>
    /// The log of the drawings of the sheet
    /// </summary>
    private readonly ILogger<SignalPathSheet> _logger;

    /// <summary>
    /// The steps whose details are open
    /// </summary>
    private readonly HashSet<string> _expanded = new HashSet<string>();

    /// <summary>
    /// The views of each row whose texts change in place, in the order of the rows
    /// </summary>
    private readonly List<RowViews> _rows = new List<RowViews>();

    /// <summary>
    /// The state of the phone
    /// </summary>
    private Label _state = new Label();

    /// <summary>
    /// The dot of the state of the phone
    /// </summary>
    private Ellipse _stateDot = new Ellipse();

    /// <summary>
    /// The route from the format of the source to the one of the device
    /// </summary>
    private Label _route = new Label();

    /// <summary>
    /// What the views show apart from their texts: a different shape builds them again
    /// </summary>
    private string? _shape;

    /// <summary>
    /// The state changed since it was shown
    /// </summary>
    private bool _changed;

    /// <summary>
    /// The changes of the state while the sheet is open
    /// </summary>
    private int _changes;

    /// <summary>
    /// The drawings that built the views while the sheet is open
    /// </summary>
    private int _builds;

    /// <summary>
    /// The drawings that updated the views in place while the sheet is open
    /// </summary>
    private int _updates;

    #endregion

    #region Constructor

    /// <summary>
    /// Creates the sheet
    /// </summary>
    /// <param name="services">The services of the app</param>
    private SignalPathSheet(IServiceProvider services)
    {
        this._server = services.GetRequiredService<PhoneServer>();
        this._host = services.GetRequiredService<LuxDroidHost>();
        this._status = services.GetRequiredService<PhoneStatus>();
        this._volume = new PhoneVolume(services.GetRequiredService<LuxDroidPlayer>(), this._host, this._server, services.GetRequiredService<ILogger<PhoneVolume>>());
        this._formats = services.GetRequiredService<Formats>();
        this._texts = services.GetRequiredService<IStringLocalizer<AppTexts>>();
        this._logger = services.GetRequiredService<ILogger<SignalPathSheet>>();
    }

    #endregion

    #region Public methods

    /// <summary>
    /// Opens the signal path of the player of the phone
    /// </summary>
    /// <param name="services">The services of the app</param>
    public static void Show(IServiceProvider services)
    {
        SignalPathSheet sheet = new SignalPathSheet(services);
        Stopwatch opened = Stopwatch.StartNew();
        VisibleTicker ticker = new VisibleTicker(Application.Current!.Dispatcher, services.GetRequiredService<AppVisibility>(), s_period, sheet.DrawChanges);

        sheet._server.Changed += sheet.OnChanged;
        sheet._host.StateChanged += sheet.OnChanged;
        sheet._volume.Changed += sheet.OnChanged;
        sheet.Draw();
        ticker.Start();
        Sheet.Show(sheet, null, () =>
        {
            ticker.Stop();
            sheet._server.Changed -= sheet.OnChanged;
            sheet._host.StateChanged -= sheet.OnChanged;
            sheet._volume.Dispose();
            sheet._logger.LogDebug(
                "signal path open {Seconds:F0} s: {Changes} changes of the state, {Builds} builds, {Updates} updates in place",
                opened.Elapsed.TotalSeconds, sheet._changes, sheet._builds, sheet._updates);
        });
    }

    #endregion

    #region Private methods

    /// <summary>
    /// Takes note of a change of the state, which the next tick draws
    /// </summary>
    private void OnChanged()
    {
        this._changed = true;
        Interlocked.Increment(ref this._changes);
    }

    /// <summary>
    /// Draws the state when it changed since it was shown
    /// </summary>
    private void DrawChanges()
    {
        if (!this._changed)
            return;

        this._changed = false;
        this.Draw();
    }

    /// <summary>
    /// Shows the path as it stands now: in the views already built when only their texts changed, otherwise in new
    /// views, which take the place of the old ones at once, so that the sheet keeps its scrolling and its drag
    /// </summary>
    private void Draw()
    {
        SignalPathPresence? signalPath = this._server.PhoneStatus?.SignalPath;
        SignalPathView? path = signalPath is null ? null : SignalPathView.Of(this._texts, this._formats, signalPath, this._status.AndroidVolume);
        IReadOnlyList<SignalPathRow> items = path is null ? Array.Empty<SignalPathRow>() : path.Items;
        List<ShownRow> rows = this.ShownRows(items);
        string shape = this.ShapeOf(path, items, rows);

        if (shape == this._shape)
        {
            Color stateColor = this._status.StateColor;
            this._updates++;
            this._state.Text = this._status.State;
            if (this._stateDot.Fill is not SolidColorBrush brush || brush.Color != stateColor)
                this._stateDot.Fill = new SolidColorBrush(stateColor);
            this._route.Text = path?.Route ?? string.Empty;
            for (int index = 0; index < rows.Count; index++)
                this._rows[index].Update(rows[index].Row, rows[index].Second);
            return;
        }

        this._builds++;
        this._shape = shape;
        this.Build(path, items, rows[rows.Count - 1]);
    }

    /// <summary>
    /// The rows in the order of the sheet: each item, the steps of a chain after its heading, and the step of the
    /// phone, which ends the path with its device, its underruns and how it plays
    /// </summary>
    /// <param name="items">The rows of the path</param>
    /// <returns>The rows</returns>
    private List<ShownRow> ShownRows(IReadOnlyList<SignalPathRow> items)
    {
        ulong? underruns = this._status.Underruns;
        List<SignalPathChip> phoneChips = new List<SignalPathChip>();
        SignalPathRow phone;
        string? phoneLine;
        List<ShownRow> rows = new List<ShownRow>();

        if (underruns is not null)
            phoneChips.Add(new SignalPathChip(this._texts["signalPath.underruns", this._formats.Number(underruns.Value)], Danger: underruns.Value > 0));
        phone = new SignalPathRow(
            PHONE_KEY, SignalPathIcon.Device, this._texts["signalPath.phone"], this._status.Output, phoneChips,
            Array.Empty<SignalPathFact>(), string.Empty, underruns > 0, Array.Empty<SignalPathRow>());
        phoneLine = this._status.Playing(this._volume);
        foreach (SignalPathRow item in items)
        {
            rows.Add(new ShownRow(item, null));
            if (item.Band)
            {
                foreach (SignalPathRow step in item.Steps)
                    rows.Add(new ShownRow(step, null));
            }
        }
        rows.Add(new ShownRow(phone, phoneLine));
        return rows;
    }

    /// <summary>
    /// The shape of the sheet: the parts of the path and of each row that need new views when they change
    /// </summary>
    /// <param name="path">The path; null without one</param>
    /// <param name="items">The rows of the path</param>
    /// <param name="rows">The rows in the order of the sheet</param>
    /// <returns>The shape</returns>
    private string ShapeOf(SignalPathView? path, IReadOnlyList<SignalPathRow> items, List<ShownRow> rows)
    {
        List<string> shapeParts = new List<string>();

        shapeParts.Add(path is null ? "-" : $"{path.Clipping};{!string.IsNullOrEmpty(path.Route)}");
        foreach (SignalPathRow item in items)
            shapeParts.Add(item.Band ? $"band{item.Steps.Count}" : "step");
        foreach (ShownRow entry in rows)
        {
            StringBuilder chips = new StringBuilder();
            foreach (SignalPathChip chip in entry.Row.Chips)
                chips.Append(chip.Danger).Append(chip.Pulse);
            shapeParts.Add(string.Join(';',
                entry.Row.Key, entry.Row.Icon, entry.Row.Problem, entry.Row.Title, !string.IsNullOrEmpty(entry.Row.Fact), entry.Second is not null,
                chips.ToString(), this._expanded.Contains(entry.Row.Key), entry.Row.Details.Count, !string.IsNullOrEmpty(entry.Row.Code)));
        }
        return string.Join('|', shapeParts);
    }

    /// <summary>
    /// Builds the views of the sheet: the handle, the title, the state with its dot, the clipping, the route, the
    /// steps with the chain in a band, and the step of the phone
    /// </summary>
    /// <param name="path">The path; null without one</param>
    /// <param name="items">The rows of the path</param>
    /// <param name="phone">The step of the phone</param>
    private void Build(SignalPathView? path, IReadOnlyList<SignalPathRow> items, ShownRow phone)
    {
        VerticalStackLayout body = new VerticalStackLayout { Padding = new Thickness(16, 8, 16, 32), Spacing = 0 };

        this._rows.Clear();
        body.Add(new BoxView { WidthRequest = 32, HeightRequest = 4, CornerRadius = 2, HorizontalOptions = LayoutOptions.Center, Margin = new Thickness(0, 0, 0, 12) }
            .Themed(BoxView.ColorProperty, Palette.Outline));
        body.Add(new Label { Text = this._texts["signalPath.sheetTitle"] }.Typed(TypeRole.TitleLarge).Themed(Label.TextColorProperty, Palette.OnSurface));
        this._stateDot = new Ellipse { WidthRequest = 10, HeightRequest = 10, VerticalOptions = LayoutOptions.Center, Fill = new SolidColorBrush(this._status.StateColor) };
        this._state = new Label { Text = this._status.State }.Typed(TypeRole.BodyMedium).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant);
        this._route = new Label { Text = path?.Route ?? string.Empty }.Typed(TypeRole.TitleMedium).Themed(Label.TextColorProperty, Palette.OnSurface);
        this._route.Margin = new Thickness(0, 4, 0, 12);
        body.Add(new HorizontalStackLayout { Spacing = 8, Margin = new Thickness(0, 4, 0, 12), Children = { this._stateDot, this._state } });
        if (path is not null)
        {
            if (path.Clipping)
                body.Add(new HorizontalStackLayout { Chip(new SignalPathChip(this._texts["signalPath.clipping"], Danger: true)).View });
            if (!string.IsNullOrEmpty(path.Route))
                body.Add(this._route);
        }
        foreach (SignalPathRow item in items)
        {
            if (item.Band)
            {
                VerticalStackLayout band = new VerticalStackLayout { Spacing = 0 };
                band.Add(this.Row(item, null));
                foreach (SignalPathRow step in item.Steps)
                    band.Add(this.Row(step, null));
                body.Add(new Border
                {
                    StrokeThickness = 1,
                    StrokeShape = new RoundRectangle { CornerRadius = 12 },
                    Padding = new Thickness(8, 4),
                    Margin = new Thickness(-8, 4),
                    Content = band,
                }.Themed(Border.StrokeProperty, Palette.Outline));
            }
            else
            {
                body.Add(this.Row(item, null));
            }
        }
        body.Add(this.Row(phone.Row, phone.Second));
        this.Content = body;
    }

    /// <summary>
    /// A step on the line: its round icon, its title and fact, the live values at the right; a tap opens or closes its
    /// details. The views whose texts change in place join <see cref="_rows"/>.
    /// </summary>
    /// <param name="row">The step</param>
    /// <param name="second">A second line under the fact; null for none</param>
    /// <returns>The view of the step</returns>
    private View Row(SignalPathRow row, string? second)
    {
        VerticalStackLayout main = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        Label title = new Label { Text = row.Title }.Typed(row.Band ? TypeRole.TitleSmall : TypeRole.BodyLarge).Themed(Label.TextColorProperty, Palette.OnSurface);
        Label? fact = !string.IsNullOrEmpty(row.Fact) ? new Label { Text = row.Fact }.Typed(TypeRole.BodySmall).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant) : null;
        Label? under = second is not null ? new Label { Text = second }.Typed(TypeRole.BodySmall).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant) : null;
        VerticalStackLayout chips = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
        List<Label> chipLabels = new List<Label>();
        Grid line = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], ColumnSpacing = 12, MinimumHeightRequest = 52 };
        VerticalStackLayout step;
        List<Label> detailLabels = new List<Label>();

        main.Add(title);
        if (fact is not null)
            main.Add(fact);
        if (under is not null)
            main.Add(under);
        foreach (SignalPathChip chip in row.Chips)
        {
            ChipView chipView = Chip(chip);
            chips.Add(chipView.View);
            chipLabels.Add(chipView.Label);
        }
        line.Add(this.Rail(row), 0);
        line.Add(main, 1);
        line.Add(chips, 2);
        step = new VerticalStackLayout { Padding = new Thickness(0, 0, 0, 4), Children = { line } };

        if (row.Details.Count > 0 || !string.IsNullOrEmpty(row.Code))
        {
            if (this._expanded.Contains(row.Key))
            {
                VerticalStackLayout details = new VerticalStackLayout { Spacing = 4, Margin = new Thickness(48, 0, 0, 8) };
                detailLabels = DetailLabels(row);
                foreach (Label label in detailLabels)
                    details.Add(label);
                step.Add(details);
            }
            step.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(() =>
                {
                    if (!this._expanded.Remove(row.Key))
                        this._expanded.Add(row.Key);
                    this.Draw();
                }),
            });
        }

        this._rows.Add(new RowViews(title, fact, under, chipLabels, detailLabels));
        return step;
    }

    /// <summary>
    /// The round icon of a step on the line that joins the steps down to the phone, which ends the path: the accent
    /// for the decoding, the rate conversion and the write, the alert for a step with a problem
    /// </summary>
    /// <param name="row">The step</param>
    /// <returns>The view of the icon on the line</returns>
    private Grid Rail(SignalPathRow row)
    {
        bool accent = row.Icon == SignalPathIcon.Decode || row.Icon == SignalPathIcon.Resample || row.Title == this._texts["signalPath.write"].Value;
        Path icon = new Path
        {
            Data = (Geometry)new PathGeometryConverter().ConvertFromInvariantString(
                row.Key == PHONE_KEY ? PHONE_DRAWING : row.Problem ? ALERT_DRAWING : s_drawings[row.Icon])!,
            StrokeThickness = 1.5,
            StrokeLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            WidthRequest = 20,
            HeightRequest = 20,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        }.Themed(Shape.StrokeProperty, row.Problem ? Palette.Error : accent ? Palette.OnPrimary : Palette.OnSurfaceVariant);
        Border node = new Border
        {
            WidthRequest = 36,
            HeightRequest = 36,
            StrokeThickness = 0,
            StrokeShape = new Ellipse(),
            VerticalOptions = LayoutOptions.Start,
            Content = icon,
        }.Themed(BackgroundColorProperty, accent ? Palette.Primary : Palette.SurfaceContainerHigh);
        Grid rail = new Grid { WidthRequest = 36 };

        if (row.Key != PHONE_KEY)
        {
            rail.Add(new BoxView { WidthRequest = 2, HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Fill }
                .Themed(BoxView.ColorProperty, Palette.Outline));
        }
        rail.Add(node);
        return rail;
    }

    /// <summary>
    /// The open details of a step: a line for each parameter or measurement, then its SoX command in monospace
    /// </summary>
    /// <param name="row">The step</param>
    /// <returns>The labels of the details</returns>
    private static List<Label> DetailLabels(SignalPathRow row)
    {
        List<Label> labels = new List<Label>();

        foreach (SignalPathFact detail in row.Details)
            labels.Add(new Label { Text = $"{detail.Label}: {detail.Value}" }.Typed(TypeRole.BodySmall).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant));
        if (!string.IsNullOrEmpty(row.Code))
        {
            Label code = new Label { Text = row.Code }.Typed(TypeRole.BodySmall).Themed(Label.TextColorProperty, Palette.OnSurfaceVariant);
            code.FontFamily = "monospace";
            labels.Add(code);
        }
        return labels;
    }

    /// <summary>
    /// A live value: tinted for a problem, with a dot for a chain that runs
    /// </summary>
    /// <param name="chip">The live value</param>
    /// <returns>The view of the value, with the label of its text</returns>
    private static ChipView Chip(SignalPathChip chip)
    {
        Label label = new Label { Text = chip.Text }.Typed(TypeRole.LabelMedium).Themed(Label.TextColorProperty, chip.Danger ? Palette.Error : Palette.OnSurface);
        HorizontalStackLayout content = new HorizontalStackLayout { Spacing = 4, Children = { label } };

        if (chip.Pulse)
            content.Insert(0, new Ellipse { WidthRequest = 6, HeightRequest = 6, VerticalOptions = LayoutOptions.Center, Fill = new SolidColorBrush(Palette.Good) });
        return new ChipView(new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Padding = new Thickness(8, 3),
            Margin = new Thickness(4, 2, 0, 2),
            HorizontalOptions = LayoutOptions.End,
            Content = content,
        }.Themed(BackgroundColorProperty, Palette.SurfaceContainerHigh), label);
    }

    #endregion

    #region Nested types

    /// <summary>
    /// A row in the order of the sheet
    /// </summary>
    /// <param name="Row">The step or the heading</param>
    /// <param name="Second">A second line under the fact; null for none</param>
    private sealed record ShownRow(SignalPathRow Row, string? Second);

    /// <summary>
    /// The view of a live value
    /// </summary>
    /// <param name="View">The view</param>
    /// <param name="Label">The label of its text</param>
    private sealed record ChipView(View View, Label Label);

    /// <summary>
    /// The labels of a row whose texts change in place
    /// </summary>
    private sealed class RowViews
    {
        #region Class fields

        /// <summary>
        /// The title
        /// </summary>
        private readonly Label _title;

        /// <summary>
        /// The fact; null for a row without one
        /// </summary>
        private readonly Label? _fact;

        /// <summary>
        /// The second line; null for a row without one
        /// </summary>
        private readonly Label? _under;

        /// <summary>
        /// The texts of the live values
        /// </summary>
        private readonly List<Label> _chips;

        /// <summary>
        /// The open details, the SoX command last; empty while they are closed
        /// </summary>
        private readonly List<Label> _details;

        #endregion

        #region Constructor

        /// <summary>
        /// Keeps the labels of a row
        /// </summary>
        /// <param name="title">The title</param>
        /// <param name="fact">The fact; null for a row without one</param>
        /// <param name="under">The second line; null for a row without one</param>
        /// <param name="chips">The texts of the live values</param>
        /// <param name="details">The open details, the SoX command last; empty while they are closed</param>
        public RowViews(Label title, Label? fact, Label? under, List<Label> chips, List<Label> details)
        {
            this._title = title;
            this._fact = fact;
            this._under = under;
            this._chips = chips;
            this._details = details;
        }

        #endregion

        #region Public methods

        /// <summary>
        /// Shows the texts of the row as it is now, which has the same shape
        /// </summary>
        /// <param name="row">The row</param>
        /// <param name="second">The second line; null for none</param>
        public void Update(SignalPathRow row, string? second)
        {
            this._title.Text = row.Title;
            this._fact?.Text = row.Fact;
            this._under?.Text = second;
            for (int index = 0; index < this._chips.Count; index++)
                this._chips[index].Text = row.Chips[index].Text;
            if (this._details.Count > 0)
            {
                for (int index = 0; index < row.Details.Count; index++)
                    this._details[index].Text = $"{row.Details[index].Label}: {row.Details[index].Value}";
                if (!string.IsNullOrEmpty(row.Code))
                    this._details[this._details.Count - 1].Text = row.Code;
            }
        }

        #endregion
    }

    #endregion
}
