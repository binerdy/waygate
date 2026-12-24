using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal readonly record struct Impact(double Time, int Body, Vec Position, double Strength);
