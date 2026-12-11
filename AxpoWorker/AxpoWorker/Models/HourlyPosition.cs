namespace AxpoWorker.Models;

public sealed record HourlyPosition(string LocalTime, double Volume, int Period)
{
}
