using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.Notes;
using AutoCareDiray.Shared.Models.PredictionData;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.ResultService;
using AutoCareDiray.Shared.Service.PredicateDateService;
using AutoCareDiray.Shared.Service.IntervalCalculator;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System.Collections.ObjectModel;

namespace AutoCareDiray.Shared.ViewModels.VehicleViewModel
{
    public partial class CardVehicleViewModel : BaseViewModel
    {
        #region Приватные поля и сервисы

        private readonly IPdfService _pdfService;
        private CancellationTokenSource _cts;

        private int _vehicleId;
        private bool _isInitialize = false;

        // Для заметок
        private bool _isNoteUpdate = false;
        private int _noteId = 0;
        private VehicleNotes _noteForUpdate;

        // Для отчетов
        private DateTime _startDate;

        #endregion

        #region Коллекции для UI

        [ObservableProperty] private ObservableCollection<WarningRepairUI> warningRepairType = new();
        [ObservableProperty] private ObservableCollection<VehicleNotes> vehicleNotes = new();
        [ObservableProperty] private ObservableCollection<RepairType> allTrackedRepairTypes = new();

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

        // Отчеты
        [ObservableProperty] private string selectedYearReport = "NowYear";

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
            StartAiWarmupInBackground(); // Запускаем прогрев ИИ в фоне

            MileageConvert = $"{VehicleCard.Mileage:N0} {VehicleCard.UnitDistance}";
            FuelTankConvert = $"{VehicleCard.FuelTank} {VehicleCard.UnitVolume}";

            _isInitialize = true;
        }

        private async Task LoadVehicleAsync()
        {
            var result = await _dataService.GetVehicleAsync(_vehicleId, _cts.Token);
            if (result is Result<Vehicle> resultVehicle && resultVehicle.Data != null)
            {
                VehicleCard = resultVehicle.Data;

                // Загружаем предупреждения о ТО и сразу считаем просрочку
                var resultWarning = IntervalCalculatroService.CalculatingWarningList(VehicleCard);
                WarningRepairType.Clear();

                if (resultWarning != null)
                {
                    foreach (var item in resultWarning)
                    {
                        double overdue = 0;

                        // Если у детали есть интервал пробега, вычисляем просрочку
                        if (item.IntervalMileage > 0)
                        {
                            double expectedMileage = item.LastServiceMileage + item.IntervalMileage;
                            overdue = VehicleCard.Mileage - expectedMileage;
                        }

                        // Заворачиваем в нашу красивую UI-модель и добавляем в список
                        WarningRepairType.Add(new WarningRepairUI
                        {
                            Repair = item,
                            OverdueMileage = overdue
                        });
                    }
                }

                // Заполняем список всех деталей (это нужно для нейросети)
                AllTrackedRepairTypes.Clear();
                if (VehicleCard.RepairTypes != null)
                {
                    foreach (var item in VehicleCard.RepairTypes) AllTrackedRepairTypes.Add(item);
                }
            }
        }

        partial void OnSelectedModeChanged(string value)
        {
            // Ленивая загрузка заметок (грузим только когда нажали на вкладку)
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
            if (result is Result<List<VehicleNotes>> resultNotes)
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

        partial void OnSelectedYearReportChanged(string value)
        {
            DateTime nowDate = DateTime.UtcNow;
            if (value == "NowYear") _startDate = new DateTime(nowDate.Year, 1, 1);
            else if (value == "PastYear") _startDate = new DateTime(nowDate.Year - 1, 1, 1);
            else _startDate = VehicleCard.YearPurchase;
        }

        [RelayCommand]
        public async void CreatePdfStatVehicle()
        {
            if (VehicleCard.PdfFile != null)
            {
                _pdfService.DeletePdf(VehicleCard.PdfFile);
            }

            var result = await _pdfService.CreatePdfStateAsync(VehicleCard, _startDate, DateTime.UtcNow);
            if (!result.Success)
            {
                await _dialogService.ShowToastAsync(result.ErrorMessage);
                return;
            }

            if (result is Result<string> resultFile)
            {
                var resultSave = await _dialogService.ShowChoiceDisplayAlertAsync("Сохранение", "Вы хотите сохранить данный PDF?", "Да", "Нет");
                if (resultSave)
                {
                    VehicleCard.PdfFile = resultFile.Data;
                    var resultUpdate = await _dataService.UpdateVehiclePdfAsync(VehicleCard.Id, VehicleCard.PdfFile, _cts.Token);

                    if (resultUpdate.Success) await _dialogService.ShowToastAsync("PDF сохранен");
                    else await _dialogService.ShowToastAsync("Ошибка при сохранении PDF");
                }
                else
                {
                    _pdfService.DeletePdf(resultFile.Data);
                }
            }
        }

        [RelayCommand]
        public async void OpenPdfFile()
        {
            if (string.IsNullOrEmpty(VehicleCard?.PdfFile))
            {
                await _dialogService.ShowToastAsync("Сначала сформируйте отчет.");
                return;
            }
            await _pdfService.OpenPdfAsync(VehicleCard.PdfFile);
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

        // Умное свойство: само поймет, просрочено по пробегу или по дате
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