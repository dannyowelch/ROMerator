using System.Windows.Media;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;

namespace ROMerator.Desktop.Charts;

public static class StatisticsChartBuilder
{
    private static readonly OxyColor PlotBackground = OxyColor.FromRgb(24, 24, 36);
    private static readonly OxyColor PlotArea = OxyColor.FromRgb(17, 17, 27);
    private static readonly OxyColor Border = OxyColor.FromRgb(49, 49, 68);
    private static readonly OxyColor Text = OxyColor.FromRgb(205, 214, 244);
    private static readonly OxyColor Muted = OxyColor.FromRgb(166, 173, 200);

    private const double OutsideLabelAxisPadding = 0.28;

    // Saturated mid-tones for bars and pie slices on a dark UI.
    private static readonly OxyColor[] SeriesPalette = [
        OxyColor.FromRgb(74, 118, 184),
        OxyColor.FromRgb(82, 142, 104),
        OxyColor.FromRgb(168, 128, 72),
        OxyColor.FromRgb(168, 92, 112),
        OxyColor.FromRgb(118, 92, 168),
        OxyColor.FromRgb(72, 138, 132),
        OxyColor.FromRgb(176, 112, 72),
        OxyColor.FromRgb(104, 104, 168),
    ];

    public static OxyColor DuplicateContainerColor { get; } = OxyColor.FromRgb(122, 61, 71);
    public static OxyColor DuplicateInnerColor { get; } = OxyColor.FromRgb(108, 74, 46);
    public static OxyColor DuplicateSimilarColor { get; } = OxyColor.FromRgb(96, 86, 52);
    public static OxyColor UniqueContentColor { get; } = OxyColor.FromRgb(72, 128, 96);

    public static PlotModel CreateHorizontalBarChart(
        string title,
        IReadOnlyList<(string Label, double Value)> items,
        string valueAxisTitle,
        int maxItems = 12,
        string? valueLabelFormat = null)
    {
        var plotModel = CreateBasePlotModel(title);
        var categoryAxis = CreateCategoryAxis();
        var valueAxis = CreateValueAxis(valueAxisTitle, reserveOutsideLabelSpace: true);

        plotModel.Axes.Add(categoryAxis);
        plotModel.Axes.Add(valueAxis);

        var slice = items.Take(maxItems).ToList();
        ConfigureBarChartLayout(plotModel, slice.Select(item => item.Label));

        var series = CreateBarSeries(
            SeriesPalette[0],
            labelPlacement: LabelPlacement.Outside,
            showValueLabels: true,
            labelFormatString: valueLabelFormat);

        foreach (var item in slice)
        {
            categoryAxis.Labels.Add(item.Label);
            series.Items.Add(new BarItem(item.Value));
        }

        plotModel.Series.Add(series);
        return plotModel;
    }

    public static PlotModel CreateStackedBarChart(
        string title,
        IReadOnlyList<string> categoryLabels,
        IReadOnlyList<(string SeriesName, IReadOnlyList<double> Values, OxyColor Color)> seriesData)
    {
        var plotModel = CreateBasePlotModel(title);
        var categoryAxis = CreateCategoryAxis();

        foreach (var label in categoryLabels)
        {
            categoryAxis.Labels.Add(label);
        }

        var valueAxis = CreateValueAxis("Files", reserveOutsideLabelSpace: true);

        plotModel.Axes.Add(categoryAxis);
        plotModel.Axes.Add(valueAxis);
        ConfigureBarChartLayout(plotModel, categoryLabels);

        foreach (var seriesInfo in seriesData)
        {
            var series = CreateBarSeries(
                seriesInfo.Color,
                seriesInfo.SeriesName,
                isStacked: true,
                showValueLabels: false);

            foreach (var value in seriesInfo.Values)
            {
                series.Items.Add(new BarItem(value));
            }

            plotModel.Series.Add(series);
        }

        ApplyLegend(plotModel);
        return plotModel;
    }

    public static PlotModel CreatePieChart(
        string title,
        IReadOnlyList<(string Label, double Value)> items,
        int maxItems = 8,
        string? trackerFormatString = null)
    {
        var plotModel = CreateBasePlotModel(title);
        var pieSeries = new PieSeries
        {
            StrokeThickness = 1,
            AngleSpan = 360,
            StartAngle = 0,
            FontSize = 11,
            TextColor = Text,
            Stroke = Border,
            InsideLabelFormat = null,
            OutsideLabelFormat = "{2:0.#}%",
            TrackerFormatString = trackerFormatString ?? "{1}: {2:0} ({3:P1})",
            RenderInLegend = false
        };

        var slice = items.Take(maxItems).ToList();
        var remainder = items.Skip(maxItems).Sum(item => item.Value);
        if (remainder > 0)
        {
            slice.Add(("Other", remainder));
        }

        var legendEntries = new List<(string Label, OxyColor Color)>(slice.Count);
        for (var index = 0; index < slice.Count; index++)
        {
            var item = slice[index];
            var color = SeriesPalette[index % SeriesPalette.Length];
            pieSeries.Slices.Add(new PieSlice(item.Label, item.Value)
            {
                Fill = color
            });
            legendEntries.Add((item.Label, color));
        }

        plotModel.Series.Add(pieSeries);
        ApplyPieChartLegend(plotModel, legendEntries);
        return plotModel;
    }

    public static PlotModel CreateStorageComparisonChart(
        string title,
        double uniqueBytes,
        double containerWasteBytes,
        double innerWasteBytes)
    {
        var plotModel = CreateBasePlotModel(title);
        var categoryAxis = CreateCategoryAxis();
        categoryAxis.Labels.Add("Storage");

        var valueAxis = CreateValueAxis("GB", reserveOutsideLabelSpace: true);

        plotModel.Axes.Add(categoryAxis);
        plotModel.Axes.Add(valueAxis);
        ConfigureBarChartLayout(plotModel, ["Storage"]);

        var uniqueSeries = CreateBarSeries(UniqueContentColor, "Unique content", isStacked: true, showValueLabels: false);
        uniqueSeries.Items.Add(new BarItem(uniqueBytes / 1_073_741_824.0));

        var containerSeries = CreateBarSeries(
            DuplicateContainerColor,
            "Container dupes",
            isStacked: true,
            showValueLabels: false);
        containerSeries.Items.Add(new BarItem(containerWasteBytes / 1_073_741_824.0));

        var innerSeries = CreateBarSeries(
            DuplicateInnerColor,
            "Inner dupes",
            isStacked: true,
            showValueLabels: false);
        innerSeries.Items.Add(new BarItem(innerWasteBytes / 1_073_741_824.0));

        plotModel.Series.Add(uniqueSeries);
        plotModel.Series.Add(containerSeries);
        plotModel.Series.Add(innerSeries);

        ApplyLegend(plotModel);
        return plotModel;
    }

    public static OxyColor ToOxyColor(Color color) =>
        OxyColor.FromArgb(color.A, color.R, color.G, color.B);

    private static CategoryAxis CreateCategoryAxis()
    {
        return new CategoryAxis
        {
            Position = AxisPosition.Left,
            TextColor = Text,
            TicklineColor = Border,
            AxislineColor = Border,
            FontSize = 11,
            IsZoomEnabled = false,
            IsPanEnabled = false
        };
    }

    private static LinearAxis CreateValueAxis(string title, bool reserveOutsideLabelSpace)
    {
        var axis = new LinearAxis
        {
            Position = AxisPosition.Bottom,
            TextColor = Muted,
            TicklineColor = Border,
            AxislineColor = Border,
            FontSize = 11,
            Title = title,
            TitleColor = Muted,
            MinimumPadding = 0,
            AbsoluteMinimum = 0,
            IsZoomEnabled = false,
            IsPanEnabled = false
        };

        if (reserveOutsideLabelSpace)
        {
            axis.MaximumPadding = OutsideLabelAxisPadding;
        }

        return axis;
    }

    private static BarSeries CreateBarSeries(
        OxyColor fillColor,
        string? title = null,
        LabelPlacement labelPlacement = LabelPlacement.Outside,
        bool isStacked = false,
        bool showValueLabels = true,
        string? labelFormatString = null)
    {
        return new BarSeries
        {
            Title = title,
            FillColor = fillColor,
            StrokeColor = OxyColors.Transparent,
            LabelFormatString = showValueLabels ? labelFormatString ?? "{0:0}" : null,
            LabelPlacement = showValueLabels ? labelPlacement : LabelPlacement.Inside,
            IsStacked = isStacked
        };
    }

    private static PlotModel CreateBasePlotModel(string title)
    {
        return new PlotModel
        {
            Title = title,
            TitleColor = Text,
            Background = PlotBackground,
            PlotAreaBackground = PlotArea,
            PlotAreaBorderColor = Border,
            TextColor = Text,
            DefaultFont = "Segoe UI"
        };
    }

    private static void ConfigureBarChartLayout(PlotModel plotModel, IEnumerable<string> categoryLabels)
    {
        var maxLabelLength = categoryLabels.Max(label => label.Length);
        var leftMargin = Math.Clamp(maxLabelLength * 6.5, 72, 220);
        plotModel.PlotMargins = new OxyThickness(leftMargin, 28, 80, 44);
    }

    private static void ApplyLegend(PlotModel plotModel)
    {
        plotModel.Legends.Add(CreateLegend());
    }

    private static void ApplyPieChartLegend(PlotModel plotModel, IReadOnlyList<(string Label, OxyColor Color)> entries)
    {
        plotModel.PlotMargins = new OxyThickness(20, 28, 160, 44);

        foreach (var entry in entries)
        {
            plotModel.Series.Add(new LegendSwatchSeries(entry.Label, entry.Color));
        }

        plotModel.Legends.Add(CreateLegend(LegendPlacement.Outside, LegendPosition.RightTop));
    }

    private static Legend CreateLegend(
        LegendPlacement placement = LegendPlacement.Inside,
        LegendPosition position = LegendPosition.RightTop)
    {
        return new Legend
        {
            LegendTextColor = Text,
            LegendBorder = Border,
            LegendBackground = PlotArea,
            LegendPlacement = placement,
            LegendPosition = position,
            LegendOrientation = LegendOrientation.Vertical,
            LegendFontSize = 11
        };
    }
}
