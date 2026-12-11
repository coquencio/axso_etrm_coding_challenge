using AxpoWorker.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection.PortableExecutable;
using System.Text;

namespace AxpoWorker.Utils
{
    public static class ExtensionMethods
    {
        public static string ToCsv(this IEnumerable<HourlyPosition> positions)
        {
            string Header = "Local Time,Volume";
            var sb = new StringBuilder();
            sb.AppendLine(Header);

            foreach (var position in positions)
            {
                string formattedVolume = position.Volume.ToString("G", CultureInfo.InvariantCulture);
                sb.AppendLine($"{position.LocalTime},{formattedVolume}");
            }

            return sb.ToString();
        }
    }
}
