using System;
using System.Collections.Generic;
using System.Text;

namespace AxpoWorker.Models
{
    public sealed record HourlyPosition(string LocalTime, double Volume);
}
