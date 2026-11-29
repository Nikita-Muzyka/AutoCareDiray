using AutoCareDiray.Shared.Extensions.ExpenseCategoryEx;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.Notes;
using AutoCareDiray.Shared.Models.pdfReport;
using AutoCareDiray.Shared.Models.RefillModel;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.pdfReport;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.IntervalCalculator;
using AutoCareDiray.Shared.Service.ResultService;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace AutoCareDiray.Service.PDF
{
    public class PdfService : IPdfService
    {
        private static readonly CultureInfo RuCulture = new("ru-RU");

        // Лист A4 в пунктах (72 DPI) — стандарт для печати
        private const float PageWidth = 595f;
        private const float PageHeight = 842f;
        private const float Margin = 36f;
        private const float ContentWidth = PageWidth - Margin * 2;
        private const float BottomLimit = PageHeight - 48f;

        // Цветовая палитра отчёта
        private static readonly SKColor HeaderNavy = SKColor.Parse("#1E293B");
        private static readonly SKColor TextDark = SKColor.Parse("#111827");
        private static readonly SKColor TextMuted = SKColor.Parse("#64748B");
        private static readonly SKColor BorderGray = SKColor.Parse("#CBD5E1");
        private static readonly SKColor CardBg = SKColor.Parse("#F8FAFC");
        private static readonly SKColor ZebraBg = SKColor.Parse("#F1F5F9");
        private static readonly SKColor WarningBg = SKColor.Parse("#FEF2F2");
        private static readonly SKColor WarningBorder = SKColor.Parse("#FECACA");
        private static readonly SKColor FuelGold = SKColor.Parse("#D99B26");
        private static readonly SKColor RepairRed = SKColor.Parse("#DC2626");
        private static readonly SKColor ExpenseBlue = SKColor.Parse("#2563EB");

        public async Task<Result> CreatePdfReportAsync(
            Vehicle vehicle,
            PdfReportOptions options,
            List<VehicleNotes>? notes = null)
        {
            if (vehicle == null)
                return Result.ErrorCreate("Данные автомобиля не переданы.");

            try
            {
                string reportsDir = Path.Combine(FileSystem.AppDataDirectory, "Reports");
                Directory.CreateDirectory(reportsDir);

                // Очищаем имя файла от спецсимволов (госномер или название может быть пустым)
                string rawTag = !string.IsNullOrWhiteSpace(vehicle.StateNumber)
                    ? vehicle.StateNumber
                    : (vehicle.NameVehicle ?? "Auto");

                string safeTag = string.Concat(rawTag.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '-'));
                if (string.IsNullOrWhiteSpace(safeTag)) safeTag = "Auto";

                string fileName = $"AutoCare_{safeTag}_{DateTime.Now:ddMMyy_HHmmss}.pdf";
                string filePath = Path.Combine(reportsDir, fileName);

                await Task.Run(() => GenerateSkiaPdf(filePath, vehicle, options, notes ?? new List<VehicleNotes>()));

                if (!File.Exists(filePath) || new FileInfo(filePath).Length < 200)
                    return Result.ErrorCreate("PDF-файл получился пустым.");

                return Result<string>.SuccessCreate(filePath);
            }
            catch (Exception ex)
            {
                return Result.ErrorCreate($"Ошибка создания PDF: {ex.Message}");
            }
        }

        public async Task<Result> OpenPdfAsync(string pdfFile)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pdfFile) || !File.Exists(pdfFile))
                    return Result.ErrorCreate("Файл отчёта не найден. Сформируйте новый отчёт.");

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await Launcher.Default.OpenAsync(new OpenFileRequest
                    {
                        Title = "Отчёт по автомобилю",
                        File = new ReadOnlyFile(pdfFile, "application/pdf")
                    });
                });

                return Result.SuccessCreate();
            }
            catch (Exception ex)
            {
                return Result.ErrorCreate($"Не удалось открыть PDF (проверьте наличие PDF-читалки): {ex.Message}");
            }
        }

        public async Task<Result> SharePdfAsync(string pdfFile, string title)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pdfFile) || !File.Exists(pdfFile))
                    return Result.ErrorCreate("Файл отчёта не найден.");

                await MainThread.InvokeOnMainThreadAsync(async () =>
                {
                    await Share.Default.RequestAsync(new ShareFileRequest
                    {
                        Title = title,
                        File = new ShareFile(pdfFile, "application/pdf")
                    });
                });

                return Result.SuccessCreate();
            }
            catch (Exception ex)
            {
                return Result.ErrorCreate($"Не удалось отправить PDF: {ex.Message}");
            }
        }

        public Result DeletePdf(string pdfFile)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pdfFile) || !File.Exists(pdfFile))
                    return Result.ErrorCreate("PDF файла не существует");

                File.Delete(pdfFile);
                return Result.SuccessCreate();
            }
            catch (Exception ex)
            {
                return Result.ErrorCreate($"Не удалось удалить PDF: {ex.Message}");
            }
        }

        // =====================================================================
        // ГЕНЕРАЦИЯ ВЕКТОРНОГО PDF ЧЕРЕЗ SKIASHARP
        // =====================================================================
        private static void GenerateSkiaPdf(
            string filePath,
            Vehicle vehicle,
            PdfReportOptions options,
            List<VehicleNotes> allNotes)
        {
            using var regularTf = SKTypeface.FromFamilyName("sans-serif", SKFontStyle.Normal) ?? SKTypeface.Default;
            using var boldTf = SKTypeface.FromFamilyName("sans-serif", SKFontStyle.Bold) ?? SKTypeface.Default;

            using var fontTitle = new SKFont(boldTf, 18f);
            using var fontH2 = new SKFont(boldTf, 12f);
            using var fontMetricBig = new SKFont(boldTf, 14f);
            using var fontBold = new SKFont(boldTf, 9.5f);
            using var fontBody = new SKFont(regularTf, 9.5f);
            using var fontSmall = new SKFont(regularTf, 8.2f);
            using var fontSmallBold = new SKFont(boldTf, 8.2f);

            string distUnit = string.IsNullOrWhiteSpace(vehicle.UnitDistance) ? "км" : vehicle.UnitDistance;
            string volUnit = string.IsNullOrWhiteSpace(vehicle.UnitVolume) ? "л" : vehicle.UnitVolume;

            bool InPeriod(DateTime dt) =>
                (!options.StartDate.HasValue || dt.Date >= options.StartDate.Value.Date) &&
                dt.Date <= options.EndDate.Date;

            var repairs = (vehicle.Repairs ?? new List<Repair>())
                .Where(r => InPeriod(r.DateRepair))
                .OrderByDescending(r => r.DateRepair)
                .ToList();

            var refills = (vehicle.Refills ?? new List<Refill>())
                .Where(r => InPeriod(r.DateRefill))
                .OrderByDescending(r => r.DateRefill)
                .ToList();

            var expenses = (vehicle.RegularExpenses ?? new List<RegularExpense>())
                .Where(e => InPeriod(e.DateExpense))
                .OrderByDescending(e => e.DateExpense)
                .ToList();

            var notes = allNotes
                .Where(n => InPeriod(n.DateCreated))
                .OrderByDescending(n => n.DateCreated)
                .ToList();

            using var stream = File.Create(filePath);
            using var document = SKDocument.CreatePdf(stream);

            int pageNumber = 1;
            SKCanvas canvas = document.BeginPage(PageWidth, PageHeight);
            float y = Margin;

            void DrawFooter()
            {
                DrawLine(canvas, Margin, PageHeight - 34f, PageWidth - Margin, PageHeight - 34f, BorderGray, 0.7f);
                DrawText(canvas, $"AutoCareDiray • Сформировано {DateTime.Now:dd.MM.yyyy HH:mm}", Margin, PageHeight - 20f, fontSmall, TextMuted);
                DrawTextRight(canvas, $"Страница {pageNumber}", PageWidth - Margin, PageHeight - 20f, fontSmall, TextMuted);
            }

            void EnsureSpace(float heightNeeded)
            {
                if (y + heightNeeded <= BottomLimit) return;
                DrawFooter();
                document.EndPage();
                pageNumber++;
                canvas = document.BeginPage(PageWidth, PageHeight);
                y = Margin;
            }

            void DrawSectionHeader(string title)
            {
                EnsureSpace(34f);
                y += 8f;
                DrawRect(canvas, Margin, y, 4f, 15f, HeaderNavy);
                DrawText(canvas, title, Margin + 10f, y + 12f, fontH2, HeaderNavy);
                y += 22f;
            }

            // -----------------------------------------------------------------
            // 1. ШАПКА ДОКУМЕНТА
            // -----------------------------------------------------------------
            DrawRoundRect(canvas, Margin, y, ContentWidth, 66f, 8f, HeaderNavy);
            DrawText(canvas, Truncate(vehicle.NameVehicle ?? "Автомобиль", fontTitle, 340f), Margin + 16f, y + 27f, fontTitle, SKColors.White);
            DrawText(canvas, $"История эксплуатации • Период: {options.PeriodLabel}", Margin + 16f, y + 47f, fontBody, SKColor.Parse("#CBD5E1"));

            if (!string.IsNullOrWhiteSpace(vehicle.StateNumber))
                DrawTextRight(canvas, vehicle.StateNumber, PageWidth - Margin - 16f, y + 27f, fontH2, FuelGold);

            DrawTextRight(canvas, $"{vehicle.Mileage.ToString("N0", RuCulture)} {distUnit}", PageWidth - Margin - 16f, y + 47f, fontBody, SKColors.White);
            y += 78f;

            // -----------------------------------------------------------------
            // 2. ПАСПОРТ АВТОМОБИЛЯ (+ ФОТО, ЕСЛИ ЕСТЬ)
            // -----------------------------------------------------------------
            if (options.IncludeVehicleInfo)
            {
                DrawSectionHeader("Информация об автомобиле");

                bool hasPhoto = !string.IsNullOrWhiteSpace(vehicle.PhotoVehicle) && File.Exists(vehicle.PhotoVehicle);
                float boxH = hasPhoto ? 102f : 68f;
                EnsureSpace(boxH + 10f);

                DrawRoundRect(canvas, Margin, y, ContentWidth, boxH, 6f, CardBg, BorderGray);

                float infoWidth = hasPhoto ? ContentWidth - 150f : ContentWidth - 20f;
                float leftX = Margin + 14f;

                if (hasPhoto)
                {
                    // Слева 6 строк, справа скруглённое фото авто
                    DrawKeyValue(canvas, "VIN-код:", Fallback(vehicle.VinCode), leftX, y + 18f, fontSmall, fontSmallBold, infoWidth);
                    DrawKeyValue(canvas, "Госномер:", Fallback(vehicle.StateNumber), leftX, y + 34f, fontSmall, fontSmallBold, infoWidth);
                    DrawKeyValue(canvas, "Тип кузова:", Fallback(vehicle.VehicleType), leftX, y + 50f, fontSmall, fontSmallBold, infoWidth);
                    DrawKeyValue(canvas, "Трансмиссия:", Fallback(vehicle.TransmissionType), leftX, y + 66f, fontSmall, fontSmallBold, infoWidth);
                    DrawKeyValue(canvas, "Дата покупки:", vehicle.YearPurchase.Year > 1970 ? vehicle.YearPurchase.ToString("dd.MM.yyyy") : "—", leftX, y + 82f, fontSmall, fontSmallBold, infoWidth);
                    DrawKeyValue(canvas, "Объём бака:", $"{vehicle.FuelTank} {volUnit}", leftX, y + 96f, fontSmall, fontSmallBold, infoWidth);

                    var photoRect = new SKRect(PageWidth - Margin - 134f, y + 8f, PageWidth - Margin - 8f, y + boxH - 8f);
                    DrawVehiclePhoto(canvas, vehicle.PhotoVehicle!, photoRect);
                }
                else
                {
                    // 2 аккуратные колонки без фото
                    float col2X = Margin + ContentWidth * 0.52f;
                    float colW = ContentWidth * 0.45f;

                    DrawKeyValue(canvas, "VIN-код:", Fallback(vehicle.VinCode), leftX, y + 20f, fontSmall, fontSmallBold, colW);
                    DrawKeyValue(canvas, "Госномер:", Fallback(vehicle.StateNumber), col2X, y + 20f, fontSmall, fontSmallBold, colW);

                    DrawKeyValue(canvas, "Кузов / КПП:", $"{Fallback(vehicle.VehicleType)} / {Fallback(vehicle.TransmissionType)}", leftX, y + 38f, fontSmall, fontSmallBold, colW);
                    DrawKeyValue(canvas, "Дата покупки:", vehicle.YearPurchase.Year > 1970 ? vehicle.YearPurchase.ToString("dd.MM.yyyy") : "—", col2X, y + 38f, fontSmall, fontSmallBold, colW);

                    DrawKeyValue(canvas, "Текущий пробег:", $"{vehicle.Mileage.ToString("N0", RuCulture)} {distUnit}", leftX, y + 56f, fontSmall, fontSmallBold, colW);
                    DrawKeyValue(canvas, "Объём бака:", $"{vehicle.FuelTank} {volUnit}", col2X, y + 56f, fontSmall, fontSmallBold, colW);
                }

                y += boxH + 10f;
            }

            // -----------------------------------------------------------------
            // 3. ФИНАНСОВАЯ СВОДКА, СТОИМОСТЬ 1 КМ И РАСХОД ТОПЛИВА
            // -----------------------------------------------------------------
            if (options.IncludeSummaryMetrics)
            {
                DrawSectionHeader($"Финансовая сводка ({options.PeriodLabel})");
                EnsureSpace(118f);

                decimal fuelSum = options.IncludeRefills ? refills.Sum(r => r.Cost) : 0m;
                decimal repairSum = options.IncludeRepairs ? repairs.Sum(r => r.Cost) : 0m;
                decimal expenseSum = options.IncludeExpenses ? expenses.Sum(e => e.Cost) : 0m;
                decimal totalSum = fuelSum + repairSum + expenseSum;

                float gap = 8f;
                float cardW = (ContentWidth - gap * 3) / 4f;
                float cardH = 50f;

                DrawMetricCard(canvas, Margin, y, cardW, cardH, "ИТОГО ПОТРАЧЕНО", FormatMoney(totalSum), HeaderNavy, fontSmall, fontMetricBig);
                DrawMetricCard(canvas, Margin + (cardW + gap), y, cardW, cardH, "ТОПЛИВО", FormatMoney(fuelSum), FuelGold, fontSmall, fontH2);
                DrawMetricCard(canvas, Margin + (cardW + gap) * 2, y, cardW, cardH, "РЕМОНТЫ И ТО", FormatMoney(repairSum), RepairRed, fontSmall, fontH2);
                DrawMetricCard(canvas, Margin + (cardW + gap) * 3, y, cardW, cardH, "ПРОЧИЕ РАСХОДЫ", FormatMoney(expenseSum), ExpenseBlue, fontSmall, fontH2);
                y += cardH + 8f;

                var (costKmVal, costKmSub) = CalcCostPerKm(vehicle, refills, repairs, totalSum, options, distUnit);
                var (avgFuelVal, avgFuelSub) = CalcAverageConsumption(vehicle, options, distUnit, volUnit);

                float halfW = (ContentWidth - gap) / 2f;
                DrawMetricCard(canvas, Margin, y, halfW, 48f, $"СТОИМОСТЬ 1 {distUnit.ToUpper()} ({costKmSub})", costKmVal, HeaderNavy, fontSmall, fontH2);
                DrawMetricCard(canvas, Margin + halfW + gap, y, halfW, 48f, $"СРЕДНИЙ РАСХОД НА 100 {distUnit.ToUpper()} ({avgFuelSub})", avgFuelVal, FuelGold, fontSmall, fontH2);
                y += 58f;
            }

            // -----------------------------------------------------------------
            // 4. ПРОСРОЧЕННЫЕ / ПРЕДСТОЯЩИЕ ТО
            // -----------------------------------------------------------------
            if (options.IncludeWarnings)
            {
                var warnings = IntervalCalculatroService.CalculatingWarningList(vehicle)?.ToList() ?? new List<RepairType>();
                DrawSectionHeader($"Требуют внимания / ТО ({warnings.Count})");

                if (!warnings.Any())
                {
                    EnsureSpace(22f);
                    DrawText(canvas, "Просроченных регламентных работ не обнаружено.", Margin, y + 12f, fontBody, TextMuted);
                    y += 22f;
                }
                else
                {
                    foreach (var w in warnings)
                    {
                        EnsureSpace(28f);
                        DrawRoundRect(canvas, Margin, y, ContentWidth, 24f, 4f, WarningBg, WarningBorder);

                        double overdue = w.IntervalMileage > 0
                            ? vehicle.Mileage - (w.LastServiceMileage + w.IntervalMileage)
                            : 0;

                        string status = overdue > 0
                            ? $"Просрочено на {overdue.ToString("N0", RuCulture)} {distUnit}"
                            : "Подошёл срок по дате";

                        DrawText(canvas, Truncate(w.TitleRepair ?? "ТО", fontBold, 270f), Margin + 10f, y + 15f, fontBold, TextDark);
                        DrawTextRight(canvas, status, PageWidth - Margin - 10f, y + 15f, fontSmallBold, RepairRed);
                        y += 28f;
                    }
                }
            }

            // -----------------------------------------------------------------
            // 5. РЕМОНТЫ И ОБСЛУЖИВАНИЕ (С ЗАПЧАСТЯМИ)
            // -----------------------------------------------------------------
            if (options.IncludeRepairs)
            {
                DrawSectionHeader($"Ремонты и обслуживание ({repairs.Count} • {FormatMoney(repairs.Sum(r => r.Cost))})");

                if (!repairs.Any())
                {
                    EnsureSpace(22f);
                    DrawText(canvas, "За выбранный период записи о ремонте отсутствуют.", Margin, y + 12f, fontBody, TextMuted);
                    y += 22f;
                }
                else
                {
                    float[] cols = { 62f, 68f, 185f, 128f, 80f };
                    string[] headers = { "Дата", $"Пробег ({distUnit})", "Выполненные работы", "Место / Выполнение", "Сумма" };

                    void DrawRepairsHeader()
                    {
                        EnsureSpace(26f);
                        DrawTableHeader(canvas, Margin, y, cols, headers, fontSmallBold);
                        y += 22f;
                    }

                    DrawRepairsHeader();

                    for (int i = 0; i < repairs.Count; i++)
                    {
                        var r = repairs[i];
                        bool hasParts = r.SpareParts != null && r.SpareParts.Any();
                        float rowH = hasParts ? 35f : 21f;

                        if (y + rowH > BottomLimit)
                        {
                            EnsureSpace(rowH + 30f);
                            DrawRepairsHeader();
                        }

                        if (i % 2 == 1) DrawRect(canvas, Margin, y, ContentWidth, rowH, ZebraBg);

                        string place = !string.IsNullOrWhiteSpace(r.ServiceName) ? r.ServiceName : Fallback(r.Job);
                        string title = r.RepairType?.TitleRepair ?? "Ремонт";

                        float x = Margin;
                        DrawText(canvas, r.DateRepair.ToString("dd.MM.yyyy"), x + 4f, y + 14f, fontSmall, TextDark); x += cols[0];
                        DrawText(canvas, r.CurrentMileage.ToString("N0", RuCulture), x + 4f, y + 14f, fontSmall, TextDark); x += cols[1];
                        DrawText(canvas, Truncate(title, fontSmallBold, cols[2] - 8f), x + 4f, y + 14f, fontSmallBold, TextDark); x += cols[2];
                        DrawText(canvas, Truncate(place, fontSmall, cols[3] - 8f), x + 4f, y + 14f, fontSmall, TextMuted); x += cols[3];
                        DrawTextRight(canvas, FormatMoney(r.Cost), x + cols[4] - 4f, y + 14f, fontSmallBold, TextDark);

                        if (hasParts)
                        {
                            string partsLine = "Запчасти: " + string.Join(", ", r.SpareParts!.Select(p =>
                                string.IsNullOrWhiteSpace(p.ArticleNumberPart)
                                    ? p.NamePart
                                    : $"{p.NamePart} ({p.ArticleNumberPart})"));
                            DrawText(canvas, Truncate(partsLine, fontSmall, ContentWidth - 16f), Margin + 8f, y + 28f, fontSmall, TextMuted);
                        }

                        DrawLine(canvas, Margin, y + rowH, PageWidth - Margin, y + rowH, BorderGray, 0.4f);
                        y += rowH;
                    }
                }
            }

            // -----------------------------------------------------------------
            // 6. ЗАПРАВКИ
            // -----------------------------------------------------------------
            if (options.IncludeRefills)
            {
                double liters = refills.Sum(r => r.VolumeLiters);
                DrawSectionHeader($"Заправки ({refills.Count} • {liters:N1} {volUnit} • {FormatMoney(refills.Sum(r => r.Cost))})");

                if (!refills.Any())
                {
                    EnsureSpace(22f);
                    DrawText(canvas, "За выбранный период записей о заправках нет.", Margin, y + 12f, fontBody, TextMuted);
                    y += 22f;
                }
                else
                {
                    float[] cols = { 62f, 68f, 75f, 78f, 160f, 80f };
                    string[] headers = { "Дата", "Пробег", "Объём", "Топливо", "АЗС / Бак", "Сумма" };

                    void DrawRefillsHeader()
                    {
                        EnsureSpace(26f);
                        DrawTableHeader(canvas, Margin, y, cols, headers, fontSmallBold);
                        y += 22f;
                    }

                    DrawRefillsHeader();

                    for (int i = 0; i < refills.Count; i++)
                    {
                        var r = refills[i];
                        const float rowH = 21f;

                        if (y + rowH > BottomLimit)
                        {
                            EnsureSpace(rowH + 30f);
                            DrawRefillsHeader();
                        }

                        if (i % 2 == 1) DrawRect(canvas, Margin, y, ContentWidth, rowH, ZebraBg);

                        string station = Fallback(r.GasStationName);
                        if (r.IsFullTank) station = station == "—" ? "Полный бак" : $"{station} (полн.)";

                        float x = Margin;
                        DrawText(canvas, r.DateRefill.ToString("dd.MM.yyyy"), x + 4f, y + 14f, fontSmall, TextDark); x += cols[0];
                        DrawText(canvas, r.Mileage.ToString("N0", RuCulture), x + 4f, y + 14f, fontSmall, TextDark); x += cols[1];
                        DrawText(canvas, $"{r.VolumeLiters:N1} {volUnit}", x + 4f, y + 14f, fontSmall, TextDark); x += cols[2];
                        DrawText(canvas, Truncate(Fallback(r.FuelType), fontSmall, cols[3] - 6f), x + 4f, y + 14f, fontSmall, TextMuted); x += cols[3];
                        DrawText(canvas, Truncate(station, fontSmall, cols[4] - 8f), x + 4f, y + 14f, fontSmall, TextMuted); x += cols[4];
                        DrawTextRight(canvas, FormatMoney(r.Cost), x + cols[5] - 4f, y + 14f, fontSmallBold, TextDark);

                        DrawLine(canvas, Margin, y + rowH, PageWidth - Margin, y + rowH, BorderGray, 0.4f);
                        y += rowH;
                    }
                }
            }

            // -----------------------------------------------------------------
            // 7. ПРОЧИЕ РАСХОДЫ (ОСАГО, НАЛОГИ, ШТРАФЫ, МОЙКИ)
            // -----------------------------------------------------------------
            if (options.IncludeExpenses)
            {
                DrawSectionHeader($"Прочие расходы ({expenses.Count} • {FormatMoney(expenses.Sum(e => e.Cost))})");

                if (!expenses.Any())
                {
                    EnsureSpace(22f);
                    DrawText(canvas, "За выбранный период прочих расходов нет.", Margin, y + 12f, fontBody, TextMuted);
                    y += 22f;
                }
                else
                {
                    float[] cols = { 62f, 125f, 166f, 90f, 80f };
                    string[] headers = { "Дата", "Категория", "Название", "Действует до", "Сумма" };

                    void DrawExpensesHeader()
                    {
                        EnsureSpace(26f);
                        DrawTableHeader(canvas, Margin, y, cols, headers, fontSmallBold);
                        y += 22f;
                    }

                    DrawExpensesHeader();

                    for (int i = 0; i < expenses.Count; i++)
                    {
                        var e = expenses[i];
                        const float rowH = 21f;

                        if (y + rowH > BottomLimit)
                        {
                            EnsureSpace(rowH + 30f);
                            DrawExpensesHeader();
                        }

                        if (i % 2 == 1) DrawRect(canvas, Margin, y, ContentWidth, rowH, ZebraBg);

                        string expDate = e.ExpirationDate.HasValue ? e.ExpirationDate.Value.ToString("dd.MM.yyyy") : "—";
                        SKColor expColor = e.ExpirationDate.HasValue && e.ExpirationDate.Value.Date < DateTime.Today
                            ? RepairRed
                            : TextMuted;

                        float x = Margin;
                        DrawText(canvas, e.DateExpense.ToString("dd.MM.yyyy"), x + 4f, y + 14f, fontSmall, TextDark); x += cols[0];
                        DrawText(canvas, Truncate(e.Category.GetExpenseCategoryName(), fontSmall, cols[1] - 6f), x + 4f, y + 14f, fontSmall, TextMuted); x += cols[1];
                        DrawText(canvas, Truncate(e.Title, fontSmallBold, cols[2] - 8f), x + 4f, y + 14f, fontSmallBold, TextDark); x += cols[2];
                        DrawText(canvas, expDate, x + 4f, y + 14f, fontSmall, expColor); x += cols[3];
                        DrawTextRight(canvas, FormatMoney(e.Cost), x + cols[4] - 4f, y + 14f, fontSmallBold, TextDark);

                        DrawLine(canvas, Margin, y + rowH, PageWidth - Margin, y + rowH, BorderGray, 0.4f);
                        y += rowH;
                    }
                }
            }

            // -----------------------------------------------------------------
            // 8. ЗАМЕТКИ ПО АВТОМОБИЛЮ
            // -----------------------------------------------------------------
            if (options.IncludeNotes)
            {
                DrawSectionHeader($"Заметки ({notes.Count})");

                if (!notes.Any())
                {
                    EnsureSpace(22f);
                    DrawText(canvas, "За выбранный период заметок нет.", Margin, y + 12f, fontBody, TextMuted);
                    y += 22f;
                }
                else
                {
                    foreach (var n in notes)
                    {
                        var lines = WrapText(n.Content ?? string.Empty, fontSmall, ContentWidth - 20f).Take(4).ToList();
                        float boxH = 26f + lines.Count * 12f;
                        EnsureSpace(boxH + 6f);

                        DrawRoundRect(canvas, Margin, y, ContentWidth, boxH, 5f, CardBg, BorderGray);
                        DrawText(canvas, Truncate(Fallback(n.Title), fontBold, ContentWidth - 95f), Margin + 10f, y + 15f, fontBold, TextDark);
                        DrawTextRight(canvas, n.DateCreated.ToString("dd.MM.yyyy"), PageWidth - Margin - 10f, y + 15f, fontSmall, TextMuted);

                        float textY = y + 29f;
                        foreach (var line in lines)
                        {
                            DrawText(canvas, line, Margin + 10f, textY, fontSmall, TextMuted);
                            textY += 12f;
                        }

                        y += boxH + 6f;
                    }
                }
            }

            DrawFooter();
            document.EndPage();
            document.Close();
        }

        // =====================================================================
        // МЕТРИКИ: СТОИМОСТЬ 1 КМ И СРЕДНИЙ РАСХОД
        // =====================================================================
        private static (string Value, string Sub) CalcCostPerKm(
            Vehicle vehicle, List<Refill> periodRefills, List<Repair> periodRepairs,
            decimal totalSum, PdfReportOptions options, string distUnit)
        {
            if (totalSum <= 0) return ("—", "нет трат");

            var allPoints = (vehicle.Refills ?? new List<Refill>())
                .Where(r => r.Mileage > 0).Select(r => (Date: r.DateRefill, Mileage: r.Mileage))
                .Concat((vehicle.Repairs ?? new List<Repair>())
                    .Where(r => r.CurrentMileage > 0).Select(r => (Date: r.DateRepair, Mileage: r.CurrentMileage)))
                .ToList();

            var periodMileages = periodRefills.Where(r => r.Mileage > 0).Select(r => r.Mileage)
                .Concat(periodRepairs.Where(r => r.CurrentMileage > 0).Select(r => r.CurrentMileage))
                .ToList();

            double? baseline = options.StartDate.HasValue
                ? allPoints.Where(p => p.Date < options.StartDate.Value).Select(p => (double?)p.Mileage).Max()
                : null;

            double? minM = baseline ?? (periodMileages.Any() ? periodMileages.Min() : null);
            double? maxM = periodMileages.Any() ? periodMileages.Max() : null;

            if (options.EndDate.Date >= DateTime.Today && vehicle.Mileage > 0 && (!maxM.HasValue || vehicle.Mileage > maxM.Value))
                maxM = vehicle.Mileage;

            if (!minM.HasValue || !maxM.HasValue || maxM.Value <= minM.Value)
                return ("—", "мало отметок");

            double dist = maxM.Value - minM.Value;
            decimal cost = totalSum / (decimal)dist;
            return ($"{cost.ToString("N2", RuCulture)} ₽/{distUnit}", $"пройдено {dist.ToString("N0", RuCulture)} {distUnit}");
        }

        private static (string Value, string Sub) CalcAverageConsumption(
            Vehicle vehicle, PdfReportOptions options, string distUnit, string volUnit)
        {
            var ordered = (vehicle.Refills ?? new List<Refill>())
                .Where(r => r.Mileage > 0 && r.VolumeLiters > 0)
                .OrderBy(r => r.DateRefill).ThenBy(r => r.Mileage)
                .ToList();

            double? lastFull = null;
            double accLiters = 0, totalDist = 0, totalLiters = 0;
            int segments = 0;

            foreach (var r in ordered)
            {
                if (!lastFull.HasValue)
                {
                    if (r.IsFullTank) { lastFull = r.Mileage; accLiters = 0; }
                    continue;
                }
                if (r.Mileage <= lastFull.Value)
                {
                    if (r.IsFullTank) { lastFull = r.Mileage; accLiters = 0; }
                    continue;
                }

                accLiters += r.VolumeLiters;
                if (r.IsFullTank)
                {
                    bool inPeriod = (!options.StartDate.HasValue || r.DateRefill.Date >= options.StartDate.Value.Date)
                                    && r.DateRefill.Date <= options.EndDate.Date;
                    if (inPeriod)
                    {
                        totalDist += r.Mileage - lastFull.Value;
                        totalLiters += accLiters;
                        segments++;
                    }
                    lastFull = r.Mileage;
                    accLiters = 0;
                }
            }

            if (totalDist <= 0 || totalLiters <= 0) return ("—", "нужно 2 полн. бака");
            double avg = (totalLiters / totalDist) * 100.0;
            return ($"{avg.ToString("F1", RuCulture)} {volUnit}/100 {distUnit}", $"замеров: {segments}");
        }

        // =====================================================================
        // ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ ОТРИСОВКИ
        // =====================================================================
        private static void DrawVehiclePhoto(SKCanvas canvas, string photoPath, SKRect destRect)
        {
            try
            {
                using var bitmap = SKBitmap.Decode(photoPath);
                if (bitmap == null || bitmap.Width == 0 || bitmap.Height == 0) return;

                // AspectFill: обрезаем лишнее по центру, чтобы фото не растягивалось
                float srcAspect = (float)bitmap.Width / bitmap.Height;
                float dstAspect = destRect.Width / destRect.Height;
                SKRect srcRect;

                if (srcAspect > dstAspect)
                {
                    float newW = bitmap.Height * dstAspect;
                    float offsetX = (bitmap.Width - newW) / 2f;
                    srcRect = new SKRect(offsetX, 0, offsetX + newW, bitmap.Height);
                }
                else
                {
                    float newH = bitmap.Width / dstAspect;
                    float offsetY = (bitmap.Height - newH) / 2f;
                    srcRect = new SKRect(0, offsetY, bitmap.Width, offsetY + newH);
                }

                canvas.Save();
                using var clipPath = new SKPath();
                clipPath.AddRoundRect(destRect, 6f, 6f);
                canvas.ClipPath(clipPath);
                canvas.DrawBitmap(bitmap, srcRect, destRect);
                canvas.Restore();

                using var borderPaint = new SKPaint
                {
                    Color = BorderGray,
                    Style = SKPaintStyle.Stroke,
                    StrokeWidth = 0.8f,
                    IsAntialias = true
                };
                canvas.DrawRoundRect(destRect, 6f, 6f, borderPaint);
            }
            catch
            {
                // Если файл фото повреждён, просто пропускаем без падения отчёта
            }
        }

        private static void DrawText(SKCanvas canvas, string text, float x, float y, SKFont font, SKColor color)
        {
            if (string.IsNullOrEmpty(text)) return;
            using var blob = SKTextBlob.Create(text, font);
            if (blob == null) return;
            using var paint = new SKPaint { Color = color, IsAntialias = true };
            canvas.DrawText(blob, x, y, paint);
        }

        private static void DrawTextRight(SKCanvas canvas, string text, float rightX, float y, SKFont font, SKColor color)
        {
            if (string.IsNullOrEmpty(text)) return;
            DrawText(canvas, text, rightX - font.MeasureText(text), y, font, color);
        }

        private static void DrawKeyValue(SKCanvas canvas, string key, string value, float x, float y, SKFont keyFont, SKFont valFont, float maxTotalWidth)
        {
            DrawText(canvas, key, x, y, keyFont, TextMuted);
            float keyW = keyFont.MeasureText(key) + 5f;
            float valMaxW = Math.Max(40f, maxTotalWidth - keyW);
            DrawText(canvas, Truncate(value, valFont, valMaxW), x + keyW, y, valFont, TextDark);
        }

        private static void DrawRect(SKCanvas canvas, float x, float y, float w, float h, SKColor fill)
        {
            using var paint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRect(new SKRect(x, y, x + w, y + h), paint);
        }

        private static void DrawRoundRect(SKCanvas canvas, float x, float y, float w, float h, float r, SKColor fill, SKColor? stroke = null)
        {
            var rect = new SKRect(x, y, x + w, y + h);
            using var fillPaint = new SKPaint { Color = fill, Style = SKPaintStyle.Fill, IsAntialias = true };
            canvas.DrawRoundRect(rect, r, r, fillPaint);

            if (stroke.HasValue)
            {
                using var strokePaint = new SKPaint { Color = stroke.Value, Style = SKPaintStyle.Stroke, StrokeWidth = 0.8f, IsAntialias = true };
                canvas.DrawRoundRect(rect, r, r, strokePaint);
            }
        }

        private static void DrawLine(SKCanvas canvas, float x1, float y1, float x2, float y2, SKColor color, float width)
        {
            using var paint = new SKPaint { Color = color, StrokeWidth = width, IsAntialias = true };
            canvas.DrawLine(x1, y1, x2, y2, paint);
        }

        private static void DrawMetricCard(SKCanvas canvas, float x, float y, float w, float h, string label, string value, SKColor valueColor, SKFont labelFont, SKFont valueFont)
        {
            DrawRoundRect(canvas, x, y, w, h, 6f, CardBg, BorderGray);
            DrawText(canvas, Truncate(label, labelFont, w - 14f), x + 8f, y + 16f, labelFont, TextMuted);
            DrawText(canvas, Truncate(value, valueFont, w - 14f), x + 8f, y + h - 11f, valueFont, valueColor);
        }

        private static void DrawTableHeader(SKCanvas canvas, float startX, float y, float[] cols, string[] headers, SKFont font)
        {
            DrawRoundRect(canvas, startX, y, ContentWidth, 20f, 3f, HeaderNavy);
            float x = startX;
            for (int i = 0; i < cols.Length; i++)
            {
                if (i == cols.Length - 1)
                    DrawTextRight(canvas, headers[i], x + cols[i] - 4f, y + 13.5f, font, SKColors.White);
                else
                    DrawText(canvas, headers[i], x + 4f, y + 13.5f, font, SKColors.White);
                x += cols[i];
            }
        }

        private static string Truncate(string text, SKFont font, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || font.MeasureText(text) <= maxWidth) return text;
            const string dots = "...";
            int len = text.Length;
            while (len > 1 && font.MeasureText(text[..len] + dots) > maxWidth)
                len--;
            return text[..len] + dots;
        }

        private static List<string> WrapText(string text, SKFont font, float maxWidth)
        {
            var lines = new List<string>();
            if (string.IsNullOrWhiteSpace(text)) return lines;

            var words = text.Replace("\r", "").Replace("\n", " ").Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string current = string.Empty;

            foreach (var word in words)
            {
                string next = string.IsNullOrEmpty(current) ? word : $"{current} {word}";
                if (font.MeasureText(next) <= maxWidth)
                {
                    current = next;
                }
                else
                {
                    if (!string.IsNullOrEmpty(current)) lines.Add(current);
                    current = Truncate(word, font, maxWidth);
                }
            }

            if (!string.IsNullOrEmpty(current)) lines.Add(current);
            return lines;
        }

        private static string Fallback(string? text) => string.IsNullOrWhiteSpace(text) ? "—" : text;
        private static string FormatMoney(decimal amount) => $"{amount.ToString("N0", RuCulture)} ₽";
    }
}