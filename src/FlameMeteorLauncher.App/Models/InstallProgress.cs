namespace FlameMeteorLauncher.App.Models;

public sealed record InstallProgress(
    string Stage,
    int Completed,
    int Total,
    string Detail)
{
    public double Percentage => Total <= 0 ? 0 : Math.Clamp(Completed * 100d / Total, 0, 100);
}
