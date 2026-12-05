using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.Notes;
using AutoCareDiray.Shared.Models.pdfReport;
using AutoCareDiray.Shared.Models.PredictionData;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.IntervalCalculator;
using AutoCareDiray.Shared.Service.PredicateDateService;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.VehicleViewModel
{
    public partial class CardVehicleViewModel : BaseViewModel
    {
        #region Приватные поля и сервисы

        private const string ReportAllTime = "За всё время";
        private const string ReportLast6Months = "За 6 месяцев";
        private const string ReportThisMonth = "За этот месяц";

        private readonly IPdfService _pdfService;
        private CancellationTokenSource _cts;

        private int _vehicleId;
        private bool _isInitialize = false;

        // Для заметок
        private bool _isNoteUpdate = false;
        private int _noteId = 0;
        private VehicleNotes _noteForUpdate;

        #endregion

        #region Коллекции для UI

        [ObservableProperty] private ObservableCollection<WarningRepairUI> warningRepairType = new();
        [ObservableProperty] private ObservableCollection<VehicleNotes> vehicleNotes = new();
        [ObservableProperty] private ObservableCollection<RepairType> allTrackedRepairTypes = new();
        [ObservableProperty] private ObservableCollection<string> reportPeriods = new();

        #endregion

        #region Свойства данных (ObservableProperty)

        [ObservableProperty] private Vehicle vehicleCard;
        [ObservableProperty] private string mileageConvert;
        [ObservableProperty] private string fuelTankConvert;

        // Навигация (меню)
        [ObservableProperty] private string selectedMode = "Info";

        // Заметки
        [ObservableProperty] private string newTitleNote;
        [ObservableProperty] private string newContentNote;
        [ObservableProperty] private string buttonName = "Добавить заметку";

        // Настройки PDF-отчёта (новое)
        [ObservableProperty] private string selectedReportPeriod = $"{DateTime.Now.Year} год";
        [ObservableProperty] private bool pdfIncludeVehicleInfo = true;
        [ObservableProperty] private bool pdfIncludeSummary = true;
        [ObservableProperty] private bool pdfIncludeWarnings = true;
        [ObservableProperty] private bool pdfIncludeRepairs = true;
        [ObservableProperty] private bool pdfIncludeRefills = true;
        [ObservableProperty] private bool pdfIncludeExpenses = true;
        [ObservableProperty] private bool pdfIncludeNotes = false;
        [ObservableProperty] private bool isPdfBusy = false;
        [ObservableProperty] private bool hasSavedPdf = false;

        // Нейросеть
        [ObservableProperty] private string predictionText = "ИИ: расчет...";
        [ObservableProperty] private double wearProgress = 0.0;
        [ObservableProperty] private bool _isBusy;
        [ObservableProperty] private RepairType selectedRepairTypeForPrediction;

        #endregion

        public CardVehicleViewModel(IDialogService dialog, IDataService data, INavigationService navigate, IPdfService pdf)
            : base(dialog, data, navigate)
        {
            _cts = new CancellationTokenSource();
            _pdfService = pdf;
        }

        #region Инициализация и загрузка

        [RelayCommand]
        public async Task InitilizeAsync(int vehicleId) // Название оставлено как в XAML.cs
        {
            if (_isInitialize) return;
            _vehicleId = vehicleId;

            await LoadVehicleAsync();
            StartAiWarmupInBackground();

            if (VehicleCard != null)
            {
                MileageConvert = $"{VehicleCard.Mileage:N0} {VehicleCard.UnitDistance}";
                FuelTankConvert = $"{VehicleCard.FuelTank} {VehicleCard.UnitVolume}";
            }

            _isInitialize = true;
        }

        private async Task LoadVehicleAsync()
        {
            var result = await _dataService.GetVehicleAsync(_vehicleId, _cts.Token);
            if (result is Result<Vehicle> resultVehicle && resultVehicle.Data != null)
            {
                VehicleCard = resultVehicle.Data;

                // Проверяем, есть ли уже сохранённый PDF и собираем периоды для отчёта
                HasSavedPdf = !string.IsNullOrEmpty(VehicleCard.PdfFile) && File.Exists(VehicleCard.PdfFile);
                BuildReportPeriods();

                // Загружаем предупреждения о ТО и сразу считаем просрочку
                var resultWarning = IntervalCalculatroService.CalculatingWarningList(VehicleCard);
                WarningRepairType.Clear();

                if (resultWarning != null)
                {
                    foreach (var item in resultWarning)
                    {
                        double overdue = 0;

                        if (item.IntervalMileage > 0)
                        {
                            double expectedMileage = item.LastServiceMileage + item.IntervalMileage;
                            overdue = VehicleCard.Mileage - expectedMileage;
                        }

                        WarningRepairType.Add(new WarningRepairUI
                        {
                            Repair = item,
                            OverdueMileage = overdue
                        });
                    }
                }

                // Заполняем список всех деталей (для нейросети)
                AllTrackedRepairTypes.Clear();
                if (VehicleCard.RepairTypes != null)
                {
                    foreach (var item in VehicleCard.RepairTypes) AllTrackedRepairTypes.Add(item);
                }
            }
        }

        partial void OnSelectedModeChanged(string value)
        {
            // Ленивая загрузка заметок
            if (value == "Notes" && !VehicleNotes.Any())
            {
                LoadNotesAsync();
            }
        }

        #endregion

        #region Работа с Заметками

        private async void LoadNotesAsync()
        {
            var result = await _dataService.GetListVehicleNotesAsync(_vehicleId, _cts.Token);
            if (result is Result<List<VehicleNotes>> resultNotes && resultNotes.Data != null)
            {
                VehicleNotes.Clear();
                foreach (var notes in resultNotes.Data) VehicleNotes.Add(notes);
            }
        }

        [RelayCommand]
        public async Task InteractionNoteAsync()
        {
            if (string.IsNullOrWhiteSpace(NewTitleNote))
            {
                await _dialogService.ShowToastAsync("Введите заголовок заметки");
                return;
            }

            var currentNote = _isNoteUpdate ? _noteForUpdate : new VehicleNotes
            {
                VehicleId = _vehicleId,
                DateCreated = DateTime.Now,
            };

            currentNote.Title = NewTitleNote;
            currentNote.Content = NewContentNote;
            currentNote.DateUpdated = DateTime.Now;

            var result = _isNoteUpdate
                ? await _dataService.UpdateVehileNoteAsync(currentNote, _cts.Token)
                : await _dataService.CreateVehicleNotesAsync(currentNote, _cts.Token);

            if (result.Success)
            {
                if (_isNoteUpdate)
                {
                    ButtonName = "Добавить заметку";
                    _isNoteUpdate = false;
                    _noteId = 0;
                    await _dialogService.ShowToastAsync("Заметка обновлена");
                }
                else
                {
                    VehicleNotes.Add(currentNote);
                    await _dialogService.ShowToastAsync("Заметка создана");
                }

                NewTitleNote = string.Empty;
                NewContentNote = string.Empty;
            }
            else
            {
                await _dialogService.ShowToastAsync(result.ErrorMessage);
            }
        }

        [RelayCommand]
        public async void ShowNotesOptions(VehicleNotes selectedNotes)
        {
            if (selectedNotes == null) return;
            var respon = await _dialogService.ShowDisplayAction();
            if (respon == "Отмена") return;

            if (respon == "Редактировать") EditNotes(selectedNotes);
            else if (respon == "Удалить") await DeleteNotesAsync(selectedNotes);
        }

        private void EditNotes(VehicleNotes note)
        {
            if (_isNoteUpdate && note.Id == _noteId)
            {
                _dialogService.ShowToastAsync("Вы уже редактируете эту заметку");
                return;
            }

            _isNoteUpdate = true;
            _noteId = note.Id;
            _noteForUpdate = note;
            ButtonName = "Сохранить изменения";
            NewTitleNote = note.Title;
            NewContentNote = note.Content;
        }

        private async Task DeleteNotesAsync(VehicleNotes note)
        {
            var result = await _dataService.DeleteVehicleNotesAsync(note.Id, _cts.Token);
            if (result.Success)
            {
                VehicleNotes.Remove(note);
                await _dialogService.ShowToastAsync("Заметка удалена");
            }
        }

        #endregion

        #region Работа с Отчетами (PDF)

        private void BuildReportPeriods()
        {
            int currentYear = DateTime.Now.Year;
            int purchaseYear = VehicleCard?.YearPurchase.Year > 1970
                ? VehicleCard.YearPurchase.Year
                : currentYear - 1;
            int startYear = Math.Min(purchaseYear, currentYear - 1);

            ReportPeriods.Clear();
            for (int year = currentYear; year >= startYear; year--)
            {
                ReportPeriods.Add($"{year} год");
            }

            ReportPeriods.Add(ReportThisMonth);
            ReportPeriods.Add(ReportLast6Months);
            ReportPeriods.Add(ReportAllTime);

            SelectedReportPeriod = $"{currentYear} год";
        }

        private (DateTime? Start, DateTime End) ResolveReportDateRange()
        {
            var now = DateTime.Now;

            if (string.IsNullOrWhiteSpace(SelectedReportPeriod) || SelectedReportPeriod == ReportAllTime)
                return (null, now);

            if (SelectedReportPeriod == ReportThisMonth)
                return (new DateTime(now.Year, now.Month, 1), now);

            if (SelectedReportPeriod == ReportLast6Months)
                return (now.AddMonths(-6).Date, now);

            string yearPart = SelectedReportPeriod.Split(' ')[0];
            if (int.TryParse(yearPart, out int year))
            {
                var start = new DateTime(year, 1, 1);
                var end = year == now.Year ? now : new DateTime(year, 12, 31, 23, 59, 59);
                return (start, end);
            }

            return (null, now);
        }

        [RelayCommand]
        public async Task CreatePdfStatVehicle()
        {
            if (IsPdfBusy || VehicleCard == null) return;

            if (!PdfIncludeVehicleInfo && !PdfIncludeSummary && !PdfIncludeWarnings &&
                !PdfIncludeRepairs && !PdfIncludeRefills && !PdfIncludeExpenses && !PdfIncludeNotes)
            {
                await _dialogService.ShowToastAsync("Выберите хотя бы один раздел для отчёта");
                return;
            }

            IsPdfBusy = true;
            try
            {
                // 1. Загружаем полные данные авто (ремонты, запчасти, заправки, расходы)
                var fullResult = await _dataService.GetVehicleForReportAsync(_vehicleId, _cts.Token);
                if (fullResult is not Result<Vehicle> fullVehicle || !fullVehicle.Success || fullVehicle.Data == null)
                {
                    await _dialogService.ShowToastAsync(fullResult.ErrorMessage ?? "Не удалось загрузить данные");
                    return;
                }

                // 2. Если включены заметки — догружаем их отдельно
                List<VehicleNotes>? notesForPdf = null;
                if (PdfIncludeNotes)
                {
                    var notesRes = await _dataService.GetListVehicleNotesAsync(_vehicleId, _cts.Token);
                    if (notesRes is Result<List<VehicleNotes>> typedNotes && typedNotes.Success)
                        notesForPdf = typedNotes.Data;
                }

                // 3. Собираем параметры отчёта
                var (startDate, endDate) = ResolveReportDateRange();
                var options = new PdfReportOptions
                {
                    PeriodLabel = SelectedReportPeriod,
                    StartDate = startDate,
                    EndDate = endDate,
                    IncludeVehicleInfo = PdfIncludeVehicleInfo,
                    IncludeSummaryMetrics = PdfIncludeSummary,
                    IncludeWarnings = PdfIncludeWarnings,
                    IncludeRepairs = PdfIncludeRepairs,
                    IncludeRefills = PdfIncludeRefills,
                    IncludeExpenses = PdfIncludeExpenses,
                    IncludeNotes = PdfIncludeNotes
                };

                // 4. Генерируем PDF через SkiaSharp
                var pdfResult = await _pdfService.CreatePdfReportAsync(fullVehicle.Data, options, notesForPdf);
                if (pdfResult is not Result<string> fileResult || !fileResult.Success || string.IsNullOrEmpty(fileResult.Data))
                {
                    await _dialogService.ShowToastAsync(pdfResult.ErrorMessage ?? "Ошибка создания PDF");
                    return;
                }

                // 5. Подтверждение сохранения
                bool shouldSave = await _dialogService.ShowChoiceDisplayAlertAsync(
                    "Отчёт готов",
                    "Сохранить и прикрепить этот PDF к автомобилю?",
                    "Сохранить",
                    "Отмена");

                if (shouldSave)
                {
                    string? oldPdf = VehicleCard.PdfFile;
                    VehicleCard.PdfFile = fileResult.Data;

                    var updateResult = await _dataService.UpdateVehiclePdfAsync(VehicleCard.Id, VehicleCard.PdfFile, _cts.Token);
                    if (updateResult.Success)
                    {
                        // Старый файл удаляем только после успешного сохранения нового
                        if (!string.IsNullOrEmpty(oldPdf) && oldPdf != fileResult.Data)
                            _pdfService.DeletePdf(oldPdf);

                        HasSavedPdf = true;
                        await _dialogService.ShowToastAsync("PDF сохранён");

                        var openResult = await _pdfService.OpenPdfAsync(VehicleCard.PdfFile);
                        if (!openResult.Success)
                            await _dialogService.ShowToastAsync(openResult.ErrorMessage);
                    }
                    else
                    {
                        VehicleCard.PdfFile = oldPdf;
                        _pdfService.DeletePdf(fileResult.Data);
                        await _dialogService.ShowToastAsync(updateResult.ErrorMessage ?? "Ошибка при сохранении PDF");
                    }
                }
                else
                {
                    _pdfService.DeletePdf(fileResult.Data);
                }
            }
            finally
            {
                IsPdfBusy = false;
            }
        }

        [RelayCommand]
        public async Task OpenPdfFile()
        {
            if (string.IsNullOrEmpty(VehicleCard?.PdfFile))
            {
                await _dialogService.ShowToastAsync("Сначала сформируйте отчёт.");
                return;
            }

            var result = await _pdfService.OpenPdfAsync(VehicleCard.PdfFile);
            if (!result.Success)
                await _dialogService.ShowToastAsync(result.ErrorMessage);
        }

        [RelayCommand]
        public async Task SharePdfFile()
        {
            if (string.IsNullOrEmpty(VehicleCard?.PdfFile))
            {
                await _dialogService.ShowToastAsync("Сначала сформируйте отчёт.");
                return;
            }

            var result = await _pdfService.SharePdfAsync(
                VehicleCard.PdfFile,
                $"Отчёт {VehicleCard.NameVehicle} ({SelectedReportPeriod})");

            if (!result.Success)
                await _dialogService.ShowToastAsync(result.ErrorMessage);
        }

        #endregion

        #region ИИ Прогнозы (Фон)

        private void StartAiWarmupInBackground()
        {
            _ = Task.Run(async () =>
            {
                var repairsResult = await _dataService.GetListRepairForVehicleAsync(_vehicleId, _cts.Token);
                if (repairsResult is Result<List<Repair>> typedResult && typedResult.Data != null)
                {
                    var repairs = typedResult.Data;
                    var list = new List<PredictionDataModel.RepairData>();

                    var validRealRepairs = repairs.Where(r => r.RepairType != null && r.RepairType.IntervalMileage > 0);
                    foreach (var repair in validRealRepairs)
                    {
                        list.Add(new PredictionDataModel.RepairData
                        {
                            Mileage = (float)repair.CurrentMileage,
                            Cost = (float)repair.Cost,
                            RepairTypeId = repair.RepairTypeId.ToString(),
                            Label = (float)(repair.CurrentMileage + repair.RepairType.IntervalMileage)
                        });
                    }

                    var service = new PredictionService();
                    service.PrepareAndTrain(list);
                }
            });
        }

        [RelayCommand]
        public async Task UpdatePredictionAsync()
        {
            if (AllTrackedRepairTypes == null || !AllTrackedRepairTypes.Any())
            {
                await _dialogService.ShowToastAsync("Нет данных о типах ремонта.");
                return;
            }

            IsBusy = true;
            PredictionText = "ИИ: анализирую паттерны износа...";

            var predictionResult = await Task.Run(() =>
            {
                var service = new PredictionService();
                var predictions = new List<(string Category, float RemainingKm, float ExpectedMileage)>();
                var validTypesToPredict = AllTrackedRepairTypes.Where(rt => rt.IntervalMileage > 0).DistinctBy(r => r.Category).ToList();

                foreach (var repairType in validTypesToPredict)
                {
                    float lastServiceMileage = repairType.LastServiceMileage > 0 ? (float)repairType.LastServiceMileage : 0f;
                    float expectedNextService = service.PredictNext(lastServiceMileage, 0f, repairType.Id.ToString());

                    if (expectedNextService > 0)
                    {
                        float remainingKm = expectedNextService - (float)VehicleCard.Mileage;
                        predictions.Add((repairType.CategoryText, remainingKm, expectedNextService));
                    }
                }

                if (!predictions.Any()) return "ИИ: Недостаточно данных для прогноза.";

                var sortedPredictions = predictions.OrderBy(p => p.RemainingKm).ToList();
                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"📊 Текущий пробег: {VehicleCard.Mileage:N0} км\n──────────────────────────────\n🔮 ПРОГНОЗ БЛИЖАЙШИХ ТО:\n");

                foreach (var pred in sortedPredictions)
                {
                    string status = pred.RemainingKm < 0 ? "⚠️ ПРОСРОЧЕНО НА:" : "⏳ Через:";
                    float absRemaining = Math.Abs(pred.RemainingKm);

                    sb.AppendLine($"🔧 {pred.Category}");
                    sb.AppendLine($"   {status} {absRemaining:N0} км");
                    sb.AppendLine($"   🚩 Плановый пробег ТО: {pred.ExpectedMileage:N0} км\n");
                }
                return sb.ToString().TrimEnd();
            });

            PredictionText = predictionResult;
            IsBusy = false;
        }

        #endregion

        [RelayCommand]
        public void CancelToken()
        {
            _cts.Cancel();
            _cts.Dispose();
            _cts = new CancellationTokenSource();
        }
    }

    public class WarningRepairUI
    {
        public RepairType Repair { get; set; }
        public double OverdueMileage { get; set; }

        public string OverdueText
        {
            get
            {
                if (OverdueMileage > 0)
                    return $"⚠️ Просрочено на: {OverdueMileage:N0} км";

                return "⚠️ Просрочено (подошел срок по дате)";
            }
        }
    }
}