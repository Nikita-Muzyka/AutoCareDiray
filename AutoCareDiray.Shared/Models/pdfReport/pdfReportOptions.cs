using System;
using System.Collections.Generic;
using System.Text;

namespace AutoCareDiray.Shared.Models.pdfReport
{
    public class PdfReportOptions
    {
        public string PeriodLabel { get; set; } = "За всё время";
        public DateTime? StartDate { get; set; } // null = без ограничения начала
        public DateTime EndDate { get; set; } = DateTime.Now;

        // Что именно включить в PDF
        public bool IncludeVehicleInfo { get; set; } = true;
        public bool IncludeSummaryMetrics { get; set; } = true;
        public bool IncludeWarnings { get; set; } = true;
        public bool IncludeRepairs { get; set; } = true;
        public bool IncludeRefills { get; set; } = true;
        public bool IncludeExpenses { get; set; } = true;
        public bool IncludeNotes { get; set; } = false;
    }
}
