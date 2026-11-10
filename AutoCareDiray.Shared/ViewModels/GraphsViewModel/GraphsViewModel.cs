using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microcharts;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.GraphsViewModel
{
    public partial class GraphsViewModel : BaseViewModel
    {
        [ObservableProperty]
        private Chart _currentChart;

        // --- ВЫБОР МАШИНЫ ---
        public ObservableCollection<Vehicle> Vehicles { get; } = new();

        [ObservableProperty]
        private Vehicle _selectedVehicle;

        // Кешируем полные данные машины, чтобы не дергать БД при каждом переключении типа графика
        private Vehicle _currentFullVehicleData;

        // --- ВЫБОР ОТЧЕТА ---
        public ObservableCollection<string> ReportTypes { get; } = new ObservableCollection<string>
        {
            "Общие расходы (Круговая)",
            "Динамика заправок (Столбчатая)",
            "Расходы на ремонты (Круговая)"
        };

        [ObservableProperty]
        private string _selectedReportType;

        // Палитра цветов для графиков
        private readonly SKColor[] _colors = new[]
        {
            SKColor.Parse("#E57373"), SKColor.Parse("#81C784"), SKColor.Parse("#64B5F6"),
            SKColor.Parse("#FFD54F"), SKColor.Parse("#BA68C8"), SKColor.Parse("#4DB6AC")
        };

        public GraphsViewModel(IDialogService dialog, IDataService data, INavigationService navigate, IMainThreadService mainThread)
            : base(dialog, data, navigate)
        {
            SelectedReportType = ReportTypes[0];
        }

        // Команда вызывается из OnAppearing в XAML.cs
        [RelayCommand]
        public async Task InitializeAsync()
        {
            var token = new CancellationToken();
            var result = await _dataService.GetListVehicleNameAsync(token);

            var resultListVeh = result as Result<List<Vehicle>>;
            // Используем твой флаг Success и проверяем Data
            if (resultListVeh != null && resultListVeh.Success && resultListVeh.Data != null)
            {
                Vehicles.Clear();
                foreach (var vehicle in resultListVeh.Data)
                {
                    Vehicles.Add(vehicle);
                }

                if (Vehicles.Any())
                {
                    SelectedVehicle = Vehicles.First(); // Автоматически вызовет OnSelectedVehicleChanged
                }
            }
            else
            {
                // Опционально: вывод ошибки, если список машин не загрузился
                // await _dialog.ShowAlertAsync("Внимание", result?.ErrorMessage ?? "Нет данных", "OK");
            }
        }

        // Загрузка полных данных при выборе конкретной машины в Picker
        async partial void OnSelectedVehicleChanged(Vehicle value)
        {
            if (value == null) return;

            var token = new CancellationToken();
            var result = await _dataService.GetFullVehicleAsync(value.Id, token);

            var resultVehicle = result as Result<Vehicle>;
            if (resultVehicle != null && resultVehicle.Success && resultVehicle.Data != null)
            {
                _currentFullVehicleData = resultVehicle.Data;
                UpdateChart(SelectedReportType); // Перерисовываем текущий график новыми данными
            }
            else
            {
                // Если что-то пошло не так (например, машина удалена)
                // await _dialog.ShowAlertAsync("Ошибка", result?.ErrorMessage, "OK");
            }
        }

        // Авто-метод от CommunityToolkit при смене типа отчета
        partial void OnSelectedReportTypeChanged(string value)
        {
            if (_currentFullVehicleData != null)
            {
                UpdateChart(value);
            }
        }

        private void UpdateChart(string reportType)
        {
            switch (reportType)
            {
                case "Общие расходы (Круговая)":
                    GenerateTotalExpensesChart();
                    break;
                case "Динамика заправок (Столбчатая)":
                    GenerateFuelChart();
                    break;
                case "Расходы на ремонты (Круговая)":
                    GenerateRepairsChart();
                    break;
            }
        }

        private void GenerateTotalExpensesChart()
        {
            // Считаем суммы из списков
            decimal totalRefills = _currentFullVehicleData.Refills?.Sum(r => r.Cost) ?? 0;
            decimal totalRepairs = _currentFullVehicleData.Repairs?.Sum(r => r.Cost) ?? 0;

            var entries = new List<ChartEntry>();

            if (totalRefills > 0)
            {
                entries.Add(new ChartEntry((float)totalRefills)
                {
                    Label = "Топливо",
                    ValueLabel = $"{totalRefills:N0} ₽",
                    Color = _colors[0]
                });
            }

            if (totalRepairs > 0)
            {
                entries.Add(new ChartEntry((float)totalRepairs)
                {
                    Label = "Ремонты",
                    ValueLabel = $"{totalRepairs:N0} ₽",
                    Color = _colors[1]
                });
            }

            // Защита от пустого графика
            if (!entries.Any())
            {
                entries.Add(new ChartEntry(1) { Label = "Нет данных", ValueLabel = "0 ₽", Color = SKColors.LightGray });
            }

            CurrentChart = new DonutChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent,
                LabelTextSize = 35f,
                LabelMode = LabelMode.RightOnly,
                HoleRadius = 0.6f
            };
        }

        private void GenerateFuelChart()
        {
            if (_currentFullVehicleData.Refills == null || !_currentFullVehicleData.Refills.Any())
            {
                CurrentChart = new BarChart { Entries = new[] { new ChartEntry(0) { Label = "Нет заправок" } } };
                return;
            }

            // Группируем заправки по Месяцу и Году (например, "Окт 24")
            var groupedRefills = _currentFullVehicleData.Refills
                .OrderBy(r => r.DateRefill)
                .GroupBy(r => new { r.DateRefill.Year, r.DateRefill.Month })
                .TakeLast(6) // Берем только последние 6 месяцев
                .Select((g, index) => new ChartEntry((float)g.Sum(r => r.Cost))
                {
                    Label = new System.DateTime(g.Key.Year, g.Key.Month, 1).ToString("MMM yy"),
                    ValueLabel = $"{g.Sum(r => r.Cost):N0}",
                    Color = _colors[index % _colors.Length]
                }).ToList();

            CurrentChart = new BarChart
            {
                Entries = groupedRefills,
                BackgroundColor = SKColors.Transparent,
                LabelTextSize = 35f,
                ValueLabelOrientation = Orientation.Horizontal
            };
        }

        private void GenerateRepairsChart()
        {
            if (_currentFullVehicleData.Repairs == null || !_currentFullVehicleData.Repairs.Any())
            {
                CurrentChart = new DonutChart { Entries = new[] { new ChartEntry(0) { Label = "Нет ремонтов" } } };
                return;
            }

            // Группируем ремонты по типу (TitleRepair)
            var groupedRepairs = _currentFullVehicleData.Repairs
                .Where(r => r.RepairType != null)
                .GroupBy(r => r.RepairType.TitleRepair)
                .Select((g, index) => new ChartEntry((float)g.Sum(r => r.Cost))
                {
                    Label = g.Key ?? "Прочее",
                    ValueLabel = $"{g.Sum(r => r.Cost):N0} ₽",
                    Color = _colors[index % _colors.Length]
                })
                .OrderByDescending(e => e.Value) // От самых дорогих к дешевым
                .ToList();

            CurrentChart = new DonutChart
            {
                Entries = groupedRepairs,
                BackgroundColor = SKColors.Transparent,
                LabelTextSize = 35f,
                LabelMode = LabelMode.RightOnly,
                HoleRadius = 0.6f
            };
        }
    }
}