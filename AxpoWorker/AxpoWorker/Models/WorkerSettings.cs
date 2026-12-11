using System;
using System.Collections.Generic;
using System.Text;

namespace AxpoWorker.Models
{
    public sealed record WorkerSettings
    {
        public string FolderPath { get; set; } = string.Empty;

        public int MinutesInterval { get; set; } = 5;
    }
}
