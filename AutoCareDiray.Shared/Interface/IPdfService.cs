using AutoCareDiray.Shared.Models.Notes;
using AutoCareDiray.Shared.Models.pdfReport;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.ResultService;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.Interface
{
    public interface IPdfService
    {
        Task<Result> CreatePdfReportAsync(
            Vehicle vehicle,
            PdfReportOptions options,
            List<VehicleNotes>? notes = null);

        Task<Result> OpenPdfAsync(string pdfFile);
        Task<Result> SharePdfAsync(string pdfFile, string title);
        Result DeletePdf(string pdfFile);
    }
}
