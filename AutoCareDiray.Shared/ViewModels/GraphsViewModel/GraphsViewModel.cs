using AutoCareDiray.Shared.Extensions.ExpenseCategoryEx;
using AutoCareDiray.Shared.Interface;
using AutoCareDiray.Shared.Models.ExpenseModel;
using AutoCareDiray.Shared.Models.RefillModel;
using AutoCareDiray.Shared.Models.RepairModel;
using AutoCareDiray.Shared.Models.VehicleModel;
using AutoCareDiray.Shared.Service.ResultService;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microcharts;
using SkiaSharp;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AutoCareDiray.Shared.ViewModels.GraphsViewModel
{
    public partial class GraphsViewModel : BaseViewModel
    {
        private static readonly CultureInfo RuCulture = new("ru-RU");

        private const string PeriodAllTime = "За всё время";
        private const string PeriodLast6Months = "За 6 месяцев";
        private const string PeriodThisMonth = "За этот месяц";

        private const string ReportOverview = "Общие расходы (структура)";
        private const string ReportMonthlyAll = "Динамика всех расходов (по месяцам)";
        private const string ReportFuelMonthly = "Заправки (по месяцам)";
        private const string ReportRepairs = "Ремонты (по видам работ)";
        private const string ReportExpenses = "Прочие расходы (по категориям)";

        private Vehicle? _currentFullVehicleData;
        private bool _isUpdatingFilters;

        // Палитра (Hex храним строкой, чтобы легко рисовать и в SkiaSharp, и в XAML-легенде)
        private readonly string[] _paletteHex =
        {
            "#D99B26", // Золотой (Топливо)
            "#E57373", // Красный (Ремонты)
            "#64B5F6", // Синий (Прочие расходы)
            "#81C784", // Зелёный
            "#BA68C8", // Фиолетовый
            "#4DB6AC", // Бирюзовый
            "#FF8A65", // Оранжевый
            "#90A4AE"  // Серо-синий
        };

        // --- КОЛЛЕКЦИИ ---
        public ObservableCollection<Vehicle> Vehicles { get; } = new();
        public ObservableCollection<string> Periods { get; } = new();
        public ObservableCollection<ChartLegendItem> LegendItems { get; } = new();

        public ObservableCollection<string> ReportTypes { get; } = new()
        {
            ReportOverview,
            ReportMonthlyAll,
            ReportFuelMonthly,
            ReportRepairs,
            ReportExpenses
        };

        // --- ВЫБРАННЫЕ ФИЛЬТРЫ ---
        [ObservableProperty] private Vehicle? _selectedVehicle;
        [ObservableProperty] private string _selectedReportType;
        [ObservableProperty] private string? _selectedPeriod;

        // Чекбоксы: что именно включить в общие графики и итоговую сумму
        [ObservableProperty] private bool _includeRefills = true;
        [ObservableProperty] private bool _includeRepairs = true;
        [ObservableProperty] private bool _includeExpenses = true;
        [ObservableProperty] private bool _isCategoryTogglesVisible = true;

        // --- ГРАФИК И ИТОГИ ---
        [ObservableProperty] private Chart? _currentChart;
        [ObservableProperty] private bool _hasChartData;
        [ObservableProperty] private string _periodSummaryTitle = $"Потрачено за {DateTime.Now.Year} год";
        [ObservableProperty] private string _formattedTotalSpent = "0 ₽";
        [ObservableProperty] private string _formattedFuelSpent = "0 ₽";
        [ObservableProperty] private string _formattedRepairSpent = "0 ₽";
        [ObservableProperty] private string _formattedExpenseSpent = "0 ₽";
        [ObservableProperty] private string _recordsCountText = "Записей: 0";

        public GraphsViewModel(
            IDialogService dialog,
            IDataService data,
            INavigationService navigate,
            IMainThreadService mainThread)
            : base(dialog, data, navigate)
        {
            _selectedReportType = ReportTypes[0];
        }

        // Вызывается из OnAppearing в GraphsView.xaml.cs
        [RelayCommand]
        public async Task InitializeAsync()
        {
            var result = await _dataService.GetListVehicleNameAsync(CancellationToken.None);

            if (result is Result<List<Vehicle>> resultListVeh && resultListVeh.Success && resultListVeh.Data != null)
            {
                int? previousVehicleId = SelectedVehicle?.Id;

                Vehicles.Clear();
                foreach (var vehicle in resultListVeh.Data)
                {
                    Vehicles.Add(vehicle);
                }

                if (Vehicles.Any())
                {
                    var target = previousVehicleId.HasValue
                        ? Vehicles.FirstOrDefault(v => v.Id == previousVehicleId.Value) ?? Vehicles.First()
                        : Vehicles.First();

                    SelectedVehicle = target;
                    await LoadFullVehicleAsync(target.Id);
                }
            }
        }

        // --- ОБРАБОТЧИКИ ИЗМЕНЕНИЙ ---
        async partial void OnSelectedVehicleChanged(Vehicle? value)
        {
            if (value == null) return;
            await LoadFullVehicleAsync(value.Id);
        }

        partial void OnSelectedPeriodChanged(string? value)
        {
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        partial void OnSelectedReportTypeChanged(string value)
        {
            IsCategoryTogglesVisible = value == ReportOverview || value == ReportMonthlyAll;
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        partial void OnIncludeRefillsChanged(bool value)
        {
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        partial void OnIncludeRepairsChanged(bool value)
        {
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        partial void OnIncludeExpensesChanged(bool value)
        {
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        // --- ЗАГРУЗКА ДАННЫХ МАШИНЫ И ПОСТРОЕНИЕ ПЕРИОДОВ ---
        private async Task LoadFullVehicleAsync(int vehicleId)
        {
            var result = await _dataService.GetFullVehicleAsync(vehicleId, CancellationToken.None);
            if (result is Result<Vehicle> resultVehicle && resultVehicle.Success && resultVehicle.Data != null)
            {
                _currentFullVehicleData = resultVehicle.Data;
                BuildAvailablePeriods();
                RefreshAnalytics();
            }
        }

        private void BuildAvailablePeriods()
        {
            _isUpdatingFilters = true;
            try
            {
                var currentYear = DateTime.Now.Year;
                var years = new HashSet<int> { currentYear };

                if (_currentFullVehicleData?.Refills != null)
                {
                    foreach (var r in _currentFullVehicleData.Refills) years.Add(r.DateRefill.Year);
                }
                if (_currentFullVehicleData?.Repairs != null)
                {
                    foreach (var r in _currentFullVehicleData.Repairs) years.Add(r.DateRepair.Year);
                }
                if (_currentFullVehicleData?.RegularExpenses != null)
                {
                    foreach (var e in _currentFullVehicleData.RegularExpenses) years.Add(e.DateExpense.Year);
                }

                string? previousPeriod = SelectedPeriod;
                Periods.Clear();

                // Сначала все годы от нового к старому ("2026 год", "2025 год"...)
                foreach (var year in years.OrderByDescending(y => y))
                {
                    Periods.Add($"{year} год");
                }

                Periods.Add(PeriodThisMonth);
                Periods.Add(PeriodLast6Months);
                Periods.Add(PeriodAllTime);

                string defaultPeriod = $"{currentYear} год";
                SelectedPeriod = previousPeriod != null && Periods.Contains(previousPeriod)
                    ? previousPeriod
                    : defaultPeriod;
            }
            finally
            {
                _isUpdatingFilters = false;
            }
        }

        // --- ФИЛЬТРАЦИЯ ПО ПЕРИОДУ И ПЕРЕСЧЁТ ---
        private bool IsInSelectedPeriod(DateTime date)
        {
            if (string.IsNullOrWhiteSpace(SelectedPeriod) || SelectedPeriod == PeriodAllTime)
                return true;

            var now = DateTime.Now;

            if (SelectedPeriod == PeriodThisMonth)
                return date.Year == now.Year && date.Month == now.Month;

            if (SelectedPeriod == PeriodLast6Months)
                return date >= now.AddMonths(-6).Date;

            // Формат "2026 год"
            var yearPart = SelectedPeriod.Split(' ')[0];
            if (int.TryParse(yearPart, out int targetYear))
                return date.Year == targetYear;

            return true;
        }

        private void RefreshAnalytics()
        {
            if (_currentFullVehicleData == null) return;

            var refills = (_currentFullVehicleData.Refills ?? new List<Refill>())
                .Where(r => IsInSelectedPeriod(r.DateRefill))
                .ToList();

            var repairs = (_currentFullVehicleData.Repairs ?? new List<Repair>())
                .Where(r => IsInSelectedPeriod(r.DateRepair))
                .ToList();

            var expenses = (_currentFullVehicleData.RegularExpenses ?? new List<RegularExpense>())
                .Where(e => IsInSelectedPeriod(e.DateExpense))
                .ToList();

            // Суммы по каждому направлению за выбранный период
            decimal fuelSum = refills.Sum(r => r.Cost);
            decimal repairSum = repairs.Sum(r => r.Cost);
            decimal expenseSum = expenses.Sum(e => e.Cost);

            FormattedFuelSpent = FormatMoney(fuelSum);
            FormattedRepairSpent = FormatMoney(repairSum);
            FormattedExpenseSpent = FormatMoney(expenseSum);

            // Заголовок карточки ("Потрачено за 2026 год", "Потрачено за всё время" и т.д.)
            PeriodSummaryTitle = SelectedPeriod switch
            {
                PeriodAllTime => "Потрачено за всё время",
                PeriodThisMonth => "Потрачено за этот месяц",
                PeriodLast6Months => "Потрачено за 6 месяцев",
                _ => $"Потрачено за {SelectedPeriod}"
            };

            // Итоговая сумма и счётчик зависят от выбранного отчёта и активных чекбоксов
            decimal displayedTotal;
            int displayedCount;

            switch (SelectedReportType)
            {
                case ReportFuelMonthly:
                    displayedTotal = fuelSum;
                    displayedCount = refills.Count;
                    GenerateFuelMonthlyChart(refills);
                    break;

                case ReportRepairs:
                    displayedTotal = repairSum;
                    displayedCount = repairs.Count;
                    GenerateRepairsChart(repairs);
                    break;

                case ReportExpenses:
                    displayedTotal = expenseSum;
                    displayedCount = expenses.Count;
                    GenerateExpensesChart(expenses);
                    break;

                case ReportMonthlyAll:
                    displayedTotal = (IncludeRefills ? fuelSum : 0)
                                   + (IncludeRepairs ? repairSum : 0)
                                   + (IncludeExpenses ? expenseSum : 0);
                    displayedCount = (IncludeRefills ? refills.Count : 0)
                                   + (IncludeRepairs ? repairs.Count : 0)
                                   + (IncludeExpenses ? expenses.Count : 0);
                    GenerateMonthlyAllChart(
                        IncludeRefills ? refills : new(),
                        IncludeRepairs ? repairs : new(),
                        IncludeExpenses ? expenses : new());
                    break;

                default: // ReportOverview
                    displayedTotal = (IncludeRefills ? fuelSum : 0)
                                   + (IncludeRepairs ? repairSum : 0)
                                   + (IncludeExpenses ? expenseSum : 0);
                    displayedCount = (IncludeRefills ? refills.Count : 0)
                                   + (IncludeRepairs ? repairs.Count : 0)
                                   + (IncludeExpenses ? expenses.Count : 0);
                    GenerateOverviewChart(
                        IncludeRefills ? fuelSum : 0,
                        IncludeRepairs ? repairSum : 0,
                        IncludeExpenses ? expenseSum : 0);
                    break;
            }

            FormattedTotalSpent = FormatMoney(displayedTotal);
            RecordsCountText = $"Операций за период: {displayedCount}";
        }

        // --- ГЕНЕРАЦИЯ ГРАФИКОВ ---

        // 1. Общие расходы (Топливо + Ремонты + Прочие расходы)
        private void GenerateOverviewChart(decimal fuelSum, decimal repairSum, decimal expenseSum)
        {
            var items = new List<(string Label, decimal Value, string Hex)>();

            if (fuelSum > 0) items.Add(("Топливо", fuelSum, _paletteHex[0]));
            if (repairSum > 0) items.Add(("Ремонты", repairSum, _paletteHex[1]));
            if (expenseSum > 0) items.Add(("Прочие расходы", expenseSum, _paletteHex[2]));

            BuildDonutWithLegend(items);
        }

        // 2. Динамика всех выбранных расходов по месяцам
        private void GenerateMonthlyAllChart(List<Refill> refills, List<Repair> repairs, List<RegularExpense> expenses)
        {
            var combined = refills.Select(r => (Date: r.DateRefill, r.Cost))
                .Concat(repairs.Select(r => (Date: r.DateRepair, r.Cost)))
                .Concat(expenses.Select(e => (Date: e.DateExpense, e.Cost)))
                .ToList();

            BuildMonthlyBarChart(combined, _paletteHex[2]);
        }

        // 3. Динамика заправок по месяцам
        private void GenerateFuelMonthlyChart(List<Refill> refills)
        {
            var data = refills.Select(r => (Date: r.DateRefill, r.Cost)).ToList();
            BuildMonthlyBarChart(data, _paletteHex[0]);
        }

        // 4. Ремонты по видам работ
        private void GenerateRepairsChart(List<Repair> repairs)
        {
            var grouped = repairs
                .Where(r => r.Cost > 0)
                .GroupBy(r => r.RepairType?.TitleRepair ?? "Прочий ремонт")
                .Select(g => (Label: g.Key, Value: g.Sum(x => x.Cost)))
                .OrderByDescending(x => x.Value)
                .Select((x, i) => (x.Label, x.Value, _paletteHex[i % _paletteHex.Length]))
                .ToList();

            BuildDonutWithLegend(grouped);
        }

        // 5. Прочие расходы (ОСАГО, налоги, штрафы, мойки и т.д.)
        private void GenerateExpensesChart(List<RegularExpense> expenses)
        {
            var grouped = expenses
                .Where(e => e.Cost > 0)
                .GroupBy(e => e.Category)
                .Select(g => (Label: g.Key.GetExpenseCategoryName(), Value: g.Sum(x => x.Cost)))
                .OrderByDescending(x => x.Value)
                .Select((x, i) => (x.Label, x.Value, _paletteHex[i % _paletteHex.Length]))
                .ToList();

            BuildDonutWithLegend(grouped);
        }

        // --- ВСПОМОГАТЕЛЬНЫЕ ПОСТРОИТЕЛИ ---

        private void BuildDonutWithLegend(List<(string Label, decimal Value, string Hex)> items)
        {
            LegendItems.Clear();

            if (!items.Any())
            {
                HasChartData = false;
                CurrentChart = null;
                return;
            }

            decimal total = items.Sum(x => x.Value);
            var entries = new List<ChartEntry>();

            foreach (var item in items)
            {
                double percent = total > 0 ? (double)(item.Value / total * 100m) : 0;

                entries.Add(new ChartEntry((float)item.Value)
                {
                    Label = item.Label,
                    ValueLabel = FormatMoney(item.Value),
                    Color = SKColor.Parse(item.Hex)
                });

                LegendItems.Add(new ChartLegendItem
                {
                    Title = item.Label,
                    FormattedAmount = FormatMoney(item.Value),
                    PercentText = $"{percent:F0}%",
                    ColorHex = item.Hex
                });
            }

            HasChartData = true;
            CurrentChart = new DonutChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent,
                LabelMode = LabelMode.None, // Подписи вынесены в аккуратную легенду ниже — не обрезаются
                HoleRadius = 0.62f
            };
        }

        private void BuildMonthlyBarChart(List<(DateTime Date, decimal Cost)> records, string barColorHex)
        {
            LegendItems.Clear();

            if (!records.Any())
            {
                HasChartData = false;
                CurrentChart = null;
                return;
            }

            var grouped = records
                .GroupBy(r => new { r.Date.Year, r.Date.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .TakeLast(12)
                .Select(g => new
                {
                    Date = new DateTime(g.Key.Year, g.Key.Month, 1),
                    Sum = g.Sum(x => x.Cost)
                })
                .ToList();

            decimal total = grouped.Sum(x => x.Sum);
            var barColor = SKColor.Parse(barColorHex);
            var axisColor = SKColor.Parse("#888888");
            var entries = new List<ChartEntry>();

            foreach (var m in grouped)
            {
                string shortLabel = m.Date.ToString("MMM", RuCulture);
                string fullLabel = m.Date.ToString("MMMM yyyy", RuCulture);
                double percent = total > 0 ? (double)(m.Sum / total * 100m) : 0;

                entries.Add(new ChartEntry((float)m.Sum)
                {
                    Label = shortLabel,
                    ValueLabel = FormatShortMoney(m.Sum),
                    Color = barColor,
                    TextColor = axisColor,
                    ValueLabelColor = barColor
                });

                LegendItems.Add(new ChartLegendItem
                {
                    Title = char.ToUpper(fullLabel[0]) + fullLabel[1..],
                    FormattedAmount = FormatMoney(m.Sum),
                    PercentText = $"{percent:F0}%",
                    ColorHex = barColorHex
                });
            }

            HasChartData = true;
            CurrentChart = new BarChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent,
                LabelTextSize = 28f,
                LabelOrientation = Orientation.Horizontal,
                ValueLabelOrientation = Orientation.Horizontal,
                Margin = 20f
            };
        }

        private static string FormatMoney(decimal amount) =>
            $"{amount.ToString("N0", RuCulture)} ₽";

        private static string FormatShortMoney(decimal amount) =>
            amount >= 10000
                ? $"{amount / 1000m:0.#}k"
                : amount.ToString("N0", RuCulture);
    }

    /// <summary>
    /// Строка детализации (легенды) под графиком.
    /// </summary>
    public class ChartLegendItem
    {
        public string Title { get; set; } = string.Empty;
        public string FormattedAmount { get; set; } = string.Empty;
        public string PercentText { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#888888";
    }
}