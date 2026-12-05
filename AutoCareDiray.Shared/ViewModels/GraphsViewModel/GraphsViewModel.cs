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
        internal static readonly CultureInfo RuCulture = new("ru-RU");
        private readonly IPreferencesService _preferencesService;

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
        public ObservableCollection<CurrencyAmountItem> CurrencyTotals { get; } = new();
        public ObservableCollection<CurrencyChartBlock> CurrencyCharts { get; } = new();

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

        [ObservableProperty] private bool _includeRefills = true;
        [ObservableProperty] private bool _includeRepairs = true;
        [ObservableProperty] private bool _includeExpenses = true;
        [ObservableProperty] private bool _isCategoryTogglesVisible = true;

        // --- ИТОГИ, ВАЛЮТЫ И ЕДИНИЦЫ ---
        [ObservableProperty] private string _periodSummaryTitle = $"Потрачено за {DateTime.Now.Year} год";
        [ObservableProperty] private string _recordsCountText = "Операций за период: 0";

        [ObservableProperty] private string _singleCurrencyTotalText = "0";
        [ObservableProperty] private bool _isSingleCurrency;
        [ObservableProperty] private bool _hasMultipleCurrencies;
        [ObservableProperty] private bool _hasChartData;
        [ObservableProperty] private bool _hasNoData = true;

        [ObservableProperty] private string _formattedFuelSpent = "—";
        [ObservableProperty] private string _formattedRepairSpent = "—";
        [ObservableProperty] private string _formattedExpenseSpent = "—";

        [ObservableProperty] private string _formattedVolumeSummary = string.Empty;
        [ObservableProperty] private string _formattedDistanceSummary = string.Empty;
        [ObservableProperty] private bool _hasVolumeSummary;
        [ObservableProperty] private bool _hasDistanceSummary;
        [ObservableProperty] private bool _hasUnitsSummary;

        public GraphsViewModel(
            IDialogService dialog,
            IDataService data,
            INavigationService navigate,
            IMainThreadService mainThread,
            IPreferencesService pref)
            : base(dialog, data, navigate)
        {
            _selectedReportType = ReportTypes[0];
            _preferencesService = pref;
        }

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

                    if (SelectedVehicle?.Id == target.Id)
                    {
                        await LoadFullVehicleAsync(target.Id);
                    }
                    else
                    {
                        SelectedVehicle = target;
                    }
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

        // --- ЗАГРУЗКА ДАННЫХ И ПЕРИОДОВ ---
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
                    foreach (var r in _currentFullVehicleData.Refills) years.Add(r.DateRefill.Year);

                if (_currentFullVehicleData?.Repairs != null)
                    foreach (var r in _currentFullVehicleData.Repairs) years.Add(r.DateRepair.Year);

                if (_currentFullVehicleData?.RegularExpenses != null)
                    foreach (var e in _currentFullVehicleData.RegularExpenses) years.Add(e.DateExpense.Year);

                string? previousPeriod = SelectedPeriod;
                Periods.Clear();

                foreach (var year in years.OrderByDescending(y => y))
                    Periods.Add($"{year} год");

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

        private bool IsInSelectedPeriod(DateTime date)
        {
            if (string.IsNullOrWhiteSpace(SelectedPeriod) || SelectedPeriod == PeriodAllTime)
                return true;

            var now = DateTime.Now;

            if (SelectedPeriod == PeriodThisMonth)
                return date.Year == now.Year && date.Month == now.Month;

            if (SelectedPeriod == PeriodLast6Months)
                return date >= now.AddMonths(-6).Date;

            var yearPart = SelectedPeriod.Split(' ')[0];
            if (int.TryParse(yearPart, out int targetYear))
                return date.Year == targetYear;

            return true;
        }

        private string ResolveCurrency(string? sign) =>
            !string.IsNullOrWhiteSpace(sign)
                ? sign.Trim()
                : _preferencesService.GetDefaultMoneySign();

        // --- ОСНОВНОЙ ПЕРЕСЧЁТ (МУЛЬТИВАЛЮТНЫЙ, БЕЗ КОНВЕРТАЦИИ) ---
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

            PeriodSummaryTitle = SelectedPeriod switch
            {
                PeriodAllTime => "Потрачено за всё время",
                PeriodThisMonth => "Потрачено за этот месяц",
                PeriodLast6Months => "Потрачено за 6 месяцев",
                _ => $"Потрачено за {SelectedPeriod}"
            };

            string fallbackCurrency = _preferencesService.GetDefaultMoneySign();

            // Разбивка по 3 направлениям в нижней части карточки — всегда показывает все валюты периода столбиком
            FormattedFuelSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                refills.Select(r => (r.Cost, r.CurrentCurrencySing)), fallbackCurrency);

            FormattedRepairSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                repairs.Select(r => (r.Cost, r.CurrentCurrencySing)), fallbackCurrency);

            FormattedExpenseSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                expenses.Select(e => (e.Cost, e.CurrentCurrencySing)), fallbackCurrency);

            // Определяем, какие записи участвуют в текущем отчёте
            List<Refill> activeRefills;
            List<Repair> activeRepairs;
            List<RegularExpense> activeExpenses;

            switch (SelectedReportType)
            {
                case ReportFuelMonthly:
                    activeRefills = refills;
                    activeRepairs = new();
                    activeExpenses = new();
                    break;

                case ReportRepairs:
                    activeRefills = new();
                    activeRepairs = repairs;
                    activeExpenses = new();
                    break;

                case ReportExpenses:
                    activeRefills = new();
                    activeRepairs = new();
                    activeExpenses = expenses;
                    break;

                default: // ReportOverview и ReportMonthlyAll
                    activeRefills = IncludeRefills ? refills : new();
                    activeRepairs = IncludeRepairs ? repairs : new();
                    activeExpenses = IncludeExpenses ? expenses : new();
                    break;
            }

            int totalOperations = activeRefills.Count + activeRepairs.Count + activeExpenses.Count;
            RecordsCountText = $"Операций за период: {totalOperations}";

            // 1. Группируем все валюты (1, 2 или 10+) без перевода
            var allEntries = activeRefills.Select(r => (r.Cost, Currency: ResolveCurrency(r.CurrentCurrencySing)))
                .Concat(activeRepairs.Select(r => (r.Cost, Currency: ResolveCurrency(r.CurrentCurrencySing))))
                .Concat(activeExpenses.Select(e => (e.Cost, Currency: ResolveCurrency(e.CurrentCurrencySing))))
                .Where(x => x.Cost > 0)
                .ToList();

            var groupedTotals = allEntries
                .GroupBy(x => x.Currency)
                .Select(g => new CurrencyAmountItem
                {
                    CurrencySign = g.Key,
                    Amount = g.Sum(x => x.Cost),
                    RecordsCount = g.Count()
                })
                .OrderByDescending(x => x.RecordsCount)
                .ThenByDescending(x => x.Amount)
                .ToList();

            CurrencyTotals.Clear();
            foreach (var item in groupedTotals)
                CurrencyTotals.Add(item);

            IsSingleCurrency = groupedTotals.Count == 1;
            HasMultipleCurrencies = groupedTotals.Count > 1;
            SingleCurrencyTotalText = groupedTotals.Count == 1
                ? groupedTotals[0].FormattedAmount
                : "0";

            // 2. Сводка по объёму (л / gal) и пробегу (км / mi) без перевода
            UpdateUnitsSummary(activeRefills, activeRepairs);

            // 3. Отдельный график + легенда для каждой встретившейся валюты
            CurrencyCharts.Clear();
            foreach (var currencyGroup in groupedTotals)
            {
                string sign = currencyGroup.CurrencySign;

                var cRefills = activeRefills.Where(r => ResolveCurrency(r.CurrentCurrencySing) == sign).ToList();
                var cRepairs = activeRepairs.Where(r => ResolveCurrency(r.CurrentCurrencySing) == sign).ToList();
                var cExpenses = activeExpenses.Where(e => ResolveCurrency(e.CurrentCurrencySing) == sign).ToList();

                var (chart, legend) = BuildChartForCurrency(cRefills, cRepairs, cExpenses, sign);

                if (chart != null)
                {
                    CurrencyCharts.Add(new CurrencyChartBlock
                    {
                        CurrencySign = sign,
                        HeaderTitle = groupedTotals.Count > 1
                            ? $"{SelectedReportType} ({sign})"
                            : SelectedReportType,
                        TotalText = $"Итого: {currencyGroup.FormattedAmount}",
                        Chart = chart,
                        LegendItems = legend
                    });
                }
            }

            HasChartData = CurrencyCharts.Count > 0;
            HasNoData = !HasChartData;
        }

        private void UpdateUnitsSummary(List<Refill> refills, List<Repair> repairs)
        {
            string fallbackVolume = _currentFullVehicleData?.UnitVolume ?? "л";
            string fallbackDistance = _currentFullVehicleData?.UnitDistance ?? "км";

            // Если позже добавишь UnitVolume прямо в модель Refill — замени fallbackVolume на r.UnitVolume
            string volumeText = MultiUnitFormatter.FormatUnitsSimultaneously(
                refills.Select(r => (r.VolumeLiters, (string?)fallbackVolume)),
                fallbackVolume,
                "N1");

            // Если позже добавишь UnitDistance в Refill/Repair — подставь его вместо fallbackDistance,
            // тогда км и mi посчитаются раздельно и выведутся рядом ("1 200 км • 350 mi")
            var distanceRecords = refills.Select(r => (Mileage: r.Mileage, Unit: fallbackDistance))
                .Concat(repairs.Select(r => (Mileage: r.CurrentMileage, Unit: fallbackDistance)))
                .Where(x => x.Mileage > 0)
                .GroupBy(x => x.Unit)
                .Select(g => (Value: g.Count() >= 2 ? g.Max(x => x.Mileage) - g.Min(x => x.Mileage) : 0, Unit: g.Key))
                .Where(x => x.Value > 0)
                .ToList();

            string distanceText = MultiUnitFormatter.FormatUnitsSimultaneously(
                distanceRecords.Select(x => (x.Value, (string?)x.Unit)),
                fallbackDistance,
                "N0");

            FormattedVolumeSummary = string.IsNullOrEmpty(volumeText) ? string.Empty : $"Топливо: {volumeText}";
            FormattedDistanceSummary = string.IsNullOrEmpty(distanceText) ? string.Empty : $"Пробег за период: {distanceText}";

            HasVolumeSummary = !string.IsNullOrEmpty(FormattedVolumeSummary);
            HasDistanceSummary = !string.IsNullOrEmpty(FormattedDistanceSummary);
            HasUnitsSummary = HasVolumeSummary || HasDistanceSummary;
        }

        // --- ПОСТРОЕНИЕ ГРАФИКА ДЛЯ КОНКРЕТНОЙ ВАЛЮТЫ ---
        private (Chart? Chart, List<ChartLegendItem> Legend) BuildChartForCurrency(
            List<Refill> refills,
            List<Repair> repairs,
            List<RegularExpense> expenses,
            string currencySign)
        {
            switch (SelectedReportType)
            {
                case ReportFuelMonthly:
                    var fuelData = refills.Select(r => (Date: r.DateRefill, r.Cost)).ToList();
                    return BuildMonthlyBarChart(fuelData, _paletteHex[0], currencySign);

                case ReportRepairs:
                    var repairGroups = repairs
                        .Where(r => r.Cost > 0)
                        .GroupBy(r => r.RepairType?.TitleRepair ?? "Прочий ремонт")
                        .Select(g => (Label: g.Key, Value: g.Sum(x => x.Cost)))
                        .OrderByDescending(x => x.Value)
                        .Select((x, i) => (x.Label, x.Value, _paletteHex[i % _paletteHex.Length]))
                        .ToList();
                    return BuildDonutWithLegend(repairGroups, currencySign);

                case ReportExpenses:
                    var expenseGroups = expenses
                        .Where(e => e.Cost > 0)
                        .GroupBy(e => e.Category)
                        .Select(g => (Label: g.Key.GetExpenseCategoryName(), Value: g.Sum(x => x.Cost)))
                        .OrderByDescending(x => x.Value)
                        .Select((x, i) => (x.Label, x.Value, _paletteHex[i % _paletteHex.Length]))
                        .ToList();
                    return BuildDonutWithLegend(expenseGroups, currencySign);

                case ReportMonthlyAll:
                    var combined = refills.Select(r => (Date: r.DateRefill, r.Cost))
                        .Concat(repairs.Select(r => (Date: r.DateRepair, r.Cost)))
                        .Concat(expenses.Select(e => (Date: e.DateExpense, e.Cost)))
                        .ToList();
                    return BuildMonthlyBarChart(combined, _paletteHex[2], currencySign);

                default: // ReportOverview
                    var overviewItems = new List<(string Label, decimal Value, string Hex)>();
                    decimal fuelSum = refills.Sum(r => r.Cost);
                    decimal repairSum = repairs.Sum(r => r.Cost);
                    decimal expenseSum = expenses.Sum(e => e.Cost);

                    if (fuelSum > 0) overviewItems.Add(("Топливо", fuelSum, _paletteHex[0]));
                    if (repairSum > 0) overviewItems.Add(("Ремонты", repairSum, _paletteHex[1]));
                    if (expenseSum > 0) overviewItems.Add(("Прочие расходы", expenseSum, _paletteHex[2]));

                    return BuildDonutWithLegend(overviewItems, currencySign);
            }
        }

        private (Chart? Chart, List<ChartLegendItem> Legend) BuildDonutWithLegend(
            List<(string Label, decimal Value, string Hex)> items,
            string currencySign)
        {
            var legend = new List<ChartLegendItem>();
            if (!items.Any())
                return (null, legend);

            decimal total = items.Sum(x => x.Value);
            var entries = new List<ChartEntry>();

            foreach (var item in items)
            {
                double percent = total > 0 ? (double)(item.Value / total * 100m) : 0;

                entries.Add(new ChartEntry((float)item.Value)
                {
                    Label = item.Label,
                    ValueLabel = FormatMoney(item.Value, currencySign),
                    Color = SKColor.Parse(item.Hex)
                });

                legend.Add(new ChartLegendItem
                {
                    Title = item.Label,
                    FormattedAmount = FormatMoney(item.Value, currencySign),
                    PercentText = $"{percent:F0}%",
                    ColorHex = item.Hex
                });
            }

            var chart = new DonutChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent,
                LabelMode = LabelMode.None,
                HoleRadius = 0.62f
            };

            return (chart, legend);
        }

        private (Chart? Chart, List<ChartLegendItem> Legend) BuildMonthlyBarChart(
            List<(DateTime Date, decimal Cost)> records,
            string barColorHex,
            string currencySign)
        {
            var legend = new List<ChartLegendItem>();
            if (!records.Any())
                return (null, legend);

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
                    ValueLabel = FormatShortMoney(m.Sum, currencySign),
                    Color = barColor,
                    TextColor = axisColor,
                    ValueLabelColor = barColor
                });

                legend.Add(new ChartLegendItem
                {
                    Title = char.ToUpper(fullLabel[0]) + fullLabel[1..],
                    FormattedAmount = FormatMoney(m.Sum, currencySign),
                    PercentText = $"{percent:F0}%",
                    ColorHex = barColorHex
                });
            }

            var chart = new BarChart
            {
                Entries = entries,
                BackgroundColor = SKColors.Transparent,
                LabelTextSize = 28f,
                LabelOrientation = Orientation.Horizontal,
                ValueLabelOrientation = Orientation.Horizontal,
                Margin = 20f
            };

            return (chart, legend);
        }

        private static string FormatMoney(decimal amount, string currencySign) =>
            $"{amount.ToString("N0", RuCulture)} {currencySign}".Trim();

        private static string FormatShortMoney(decimal amount, string currencySign) =>
            amount >= 10000
                ? $"{amount / 1000m:0.#}k {currencySign}".Trim()
                : $"{amount.ToString("N0", RuCulture)} {currencySign}".Trim();
    }

    public class ChartLegendItem
    {
        public string Title { get; set; } = string.Empty;
        public string FormattedAmount { get; set; } = string.Empty;
        public string PercentText { get; set; } = string.Empty;
        public string ColorHex { get; set; } = "#888888";
    }

    public class CurrencyAmountItem
    {
        public string CurrencySign { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public int RecordsCount { get; set; }

        public string FormattedAmount =>
            $"{Amount.ToString("N0", GraphsViewModel.RuCulture)} {CurrencySign}".Trim();

        public string RecordsText => $"{RecordsCount} зап.";
    }

    public class CurrencyChartBlock
    {
        public string CurrencySign { get; set; } = string.Empty;
        public string HeaderTitle { get; set; } = string.Empty;
        public string TotalText { get; set; } = string.Empty;
        public Chart? Chart { get; set; }
        public List<ChartLegendItem> LegendItems { get; set; } = new();
    }

    public static class MultiUnitFormatter
    {
        public static string FormatCurrenciesMultiline(
            IEnumerable<(decimal Cost, string? Currency)> items,
            string fallbackCurrency)
        {
            var lines = items
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Currency) ? fallbackCurrency : x.Currency.Trim())
                .Select(g => new { Currency = g.Key, Sum = g.Sum(x => x.Cost) })
                .Where(x => x.Sum > 0)
                .OrderByDescending(x => x.Sum)
                .Select(x => $"{x.Sum.ToString("N0", GraphsViewModel.RuCulture)} {x.Currency}".Trim())
                .ToList();

            return lines.Count > 0 ? string.Join(Environment.NewLine, lines) : "—";
        }

        public static string FormatUnitsSimultaneously(
            IEnumerable<(double Value, string? Unit)> items,
            string fallbackUnit,
            string numberFormat = "N0")
        {
            var parts = items
                .Where(x => x.Value > 0)
                .GroupBy(x => string.IsNullOrWhiteSpace(x.Unit) ? fallbackUnit : x.Unit.Trim())
                .Select(g => $"{g.Sum(x => x.Value).ToString(numberFormat, GraphsViewModel.RuCulture)} {g.Key}")
                .ToList();

            return parts.Count > 0 ? string.Join(" • ", parts) : string.Empty;
        }
    }
}