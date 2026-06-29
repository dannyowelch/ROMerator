using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Series;

namespace ROMerator.Desktop.Charts;

/// <summary>
/// Legend-only series used because <see cref="PieSeries"/> does not render slice legends.
/// </summary>
internal sealed class LegendSwatchSeries : Series
{
    private readonly OxyColor _color;

    public LegendSwatchSeries(string title, OxyColor color)
    {
        Title = title;
        _color = color;
    }

    public override void Render(IRenderContext rc)
    {
    }

    public override void RenderLegend(IRenderContext rc, OxyRect legendBox)
    {
        rc.FillRectangle(legendBox, _color, EdgeRenderingMode.Automatic);
    }

    protected override bool AreAxesRequired() => false;

    protected override void EnsureAxes()
    {
    }

    protected override bool IsUsing(Axis axis) => false;

    protected override void SetDefaultValues()
    {
    }

    protected override void UpdateAxisMaxMin()
    {
    }

    protected override void UpdateData()
    {
    }

    protected override void UpdateMaxMin()
    {
    }
}
