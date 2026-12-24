using SkiaSharp;
using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed record StageMoment(SKCanvas Canvas, SKSize Size, Lens Lens, double Time, double RestAt, double Opacity);
