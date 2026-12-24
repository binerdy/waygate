using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Throwing;

internal sealed record Launch(Solid Solid, Vec Position, Vec Velocity, Turn Turn, Vec Spin, double Delay);
