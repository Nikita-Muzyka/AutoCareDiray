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

        private const string PeriodAllTime = "Всё время";
        private const string PeriodLast6Months = "6 месяцев";
        private const string PeriodThisMonth = "Этот месяц";
        private const string PeriodCustom = "Свой период";

        private const string ReportOverview = "Структура";
        private const string ReportMonthlyAll = "По месяцам";
        private const string ReportFuelMonthly = "Заправки";
        private const string ReportFuelPrice = "Цена за 1 л";
        private const string ReportRepairs = "Ремонты";
        private const string ReportExpenses = "Прочее";

        private const string StyleDonut = "Кольцо";
        private const string StyleBar = "Столбцы";
        private const string StyleLine = "Линия";
        private const string StyleRadial = "Шкалы";

        private Vehicle? _currentFullVehicleData;
        private bool _isUpdatingFilters;

        // Палитра в стиле Carbon & Signal Amber
        private readonly string[] _paletteHex =
        {
            "#F59E0B", // Signal Amber (Топливо)
            "#EF4444", // Coral Red (Ремонты)
            "#3B82F6", // Electric Blue (Прочее)
            "#10B981", // Emerald
            "#8B5CF6", // Violet
            "#06B6D4", // Cyan
            "#F97316", // Orange
            "#64748B"  // Slate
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
            ReportFuelPrice,
            ReportRepairs,
            ReportExpenses
        };

        public ObservableCollection<string> ChartStyles { get; } = new()
        {
            StyleDonut,
            StyleBar,
            StyleLine,
            StyleRadial
        };

        // --- ВЫБРАННЫЕ ФИЛЬТРЫ ---
        [ObservableProperty] private Vehicle? _selectedVehicle;
        [ObservableProperty] private string _selectedReportType;
        [ObservableProperty] private string _selectedChartStyle;
        [ObservableProperty] private string? _selectedPeriod;

        [ObservableProperty] private DateTime _customStartDate = DateTime.Now.AddMonths(-1).Date;
        [ObservableProperty] private DateTime _customEndDate = DateTime.Now.Date;
        [ObservableProperty] private bool _isCustomPeriodVisible;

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
            _selectedChartStyle = StyleDonut;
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
                    Vehicles.Add(vehicle);

                if (Vehicles.Any())
                {
                    var target = previousVehicleId.HasValue
                        ? Vehicles.FirstOrDefault(v => v.Id == previousVehicleId.Value) ?? Vehicles.First()
                        : Vehicles.First();

                    if (SelectedVehicle?.Id == target.Id)
                        await LoadFullVehicleAsync(target.Id);
                    else
                        SelectedVehicle = target;
                }
            }
        }

        // --- КОМАНДЫ ДЛЯ ЖИДКИХ ЧИПОВ И ИНТЕРАКТИВНЫХ ПЛИТОК ---
        [RelayCommand]
        private void SelectVehicle(Vehicle? vehicle)
        {
            if (vehicle != null && !ReferenceEquals(SelectedVehicle, vehicle))
                SelectedVehicle = vehicle;
        }

        [RelayCommand]
        private void SelectPeriod(string? period)
        {
            if (!string.IsNullOrEmpty(period) && SelectedPeriod != period)
                SelectedPeriod = period;
        }

        [RelayCommand]
        private void SelectReportType(string? reportType)
        {
            if (!string.IsNullOrEmpty(reportType) && SelectedReportType != reportType)
                SelectedReportType = reportType;
        }

        [RelayCommand]
        private void SelectChartStyle(string? style)
        {
            if (!string.IsNullOrEmpty(style) && SelectedChartStyle != style)
                SelectedChartStyle = style;
        }

        [RelayCommand]
        private void ToggleRefills()
        {
            if (IsCategoryTogglesVisible) IncludeRefills = !IncludeRefills;
        }

        [RelayCommand]
        private void ToggleRepairs()
        {
            if (IsCategoryTogglesVisible) IncludeRepairs = !IncludeRepairs;
        }

        [RelayCommand]
        private void ToggleExpenses()
        {
            if (IsCategoryTogglesVisible) IncludeExpenses = !IncludeExpenses;
        }

        // --- ОБРАБОТЧИКИ ИЗМЕНЕНИЙ ---
        async partial void OnSelectedVehicleChanged(Vehicle? value)
        {
            if (value == null) return;
            await LoadFullVehicleAsync(value.Id);
        }

        partial void OnSelectedPeriodChanged(string? value)
        {
            IsCustomPeriodVisible = value == PeriodCustom;
            if (!_isUpdatingFilters) RefreshAnalytics();
        }

        partial void OnCustomStartDateChanged(DateTime value)
        {
            if (!_isUpdatingFilters && IsCustomPeriodVisible) RefreshAnalytics();
        }

        partial void OnCustomEndDateChanged(DateTime value)
        {
            if (!_isUpdatingFilters && IsCustomPeriodVisible) RefreshAnalytics();
        }

        partial void OnSelectedReportTypeChanged(string value)
        {
            IsCategoryTogglesVisible = value == ReportOverview || value == ReportMonthlyAll;

            // Умный автовыбор подходящего типа графика при смене отчёта (пользователь может переключить вручную)
            _isUpdatingFilters = true;
            try
            {
                SelectedChartStyle = value switch
                {
                    ReportFuelPrice => StyleLine,
                    ReportMonthlyAll or ReportFuelMonthly => StyleBar,
                    _ => StyleDonut
                };
            }
            finally
            {
                _isUpdatingFilters = false;
            }

            RefreshAnalytics();
        }

        partial void OnSelectedChartStyleChanged(string value)
        {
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
                Periods.Add(PeriodCustom);

                string defaultPeriod = $"{currentYear} год";
                SelectedPeriod = previousPeriod != null && Periods.Contains(previousPeriod)
                    ? previousPeriod
                    : defaultPeriod;

                IsCustomPeriodVisible = SelectedPeriod == PeriodCustom;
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

            if (SelectedPeriod == PeriodCustom)
                return date.Date >= CustomStartDate.Date && date.Date <= CustomEndDate.Date;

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
                PeriodCustom => $"Период: {CustomStartDate:dd.MM.yy} – {CustomEndDate:dd.MM.yy}",
                _ => $"Потрачено за {SelectedPeriod}"
            };

            string fallbackCurrency = _preferencesService.GetDefaultMoneySign();

            FormattedFuelSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                refills.Select(r => (r.Cost, r.CurrentCurrencySing)), fallbackCurrency);

            FormattedRepairSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                repairs.Select(r => (r.Cost, r.CurrentCurrencySing)), fallbackCurrency);

            FormattedExpenseSpent = MultiUnitFormatter.FormatCurrenciesMultiline(
                expenses.Select(e => (e.Cost, e.CurrentCurrencySing)), fallbackCurrency);

            List<Refill> activeRefills;
            List<Repair> activeRepairs;
            List<RegularExpense> activeExpenses;

            switch (SelectedReportType)
            {
                case ReportFuelMonthly:
                case ReportFuelPrice:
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

                default:
                    activeRefills = IncludeRefills ? refills : new();
                    activeRepairs = IncludeRepairs ? repairs : new();
                    activeExpenses = IncludeExpenses ? expenses : new();
                    break;
            }

            int totalOperations = activeRefills.Count + activeRepairs.Count + activeExpenses.Count;
            RecordsCountText = $"Операций за период: {totalOperations}";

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

            double periodDistance = UpdateUnitsSummary(activeRefills, activeRepairs);
            string distanceUnit = _currentFullVehicleData.UnitDistance ?? "км";
            string volumeUnit = _currentFullVehicleData.UnitVolume ?? "л";

            CurrencyCharts.Clear();
            foreach (var currencyGroup in groupedTotals)
            {
                string sign = currencyGroup.CurrencySign;

                var cRefills = activeRefills.Where(r => ResolveCurrency(r.CurrentCurrencySing) == sign).ToList();
                var cRepairs = activeRepairs.Where(r => ResolveCurrency(r.CurrentCurrencySing) == sign).ToList();
                var cExpenses = activeExpenses.Where(e => ResolveCurrency(e.CurrentCurrencySing) == sign).ToList();

                var points = BuildDataPoints(cRefills, cRepairs, cExpenses, sign, volumeUnit);
                if (!points.Any()) continue;

                bool isUnitPriceMode = SelectedReportType == ReportFuelPrice;
                var chart = CreateStyledChart(points, SelectedChartStyle, sign, isUnitPriceMode);
                var legend = BuildLegend(points, sign, isUnitPriceMode);

                // Расчёт KPI-метрик для карточки валюты
                var allDates = cRefills.Select(r => r.DateRefill)
                    .Concat(cRepairs.Select(r => r.DateRepair))
                    .Concat(cExpenses.Select(e => e.DateExpense))
                    .ToList();

                int activeMonths = Math.Max(1, allDates.Select(d => (d.Year, d.Month)).Distinct().Count());
                decimal avgPerMonth = currencyGroup.Amount / activeMonths;
                decimal avgCheck = currencyGroup.RecordsCount > 0
                    ? currencyGroup.Amount / currencyGroup.RecordsCount
                    : 0;

                string kpi1Label, kpi1Value, kpi2Label, kpi2Value, kpi3Label, kpi3Value;

                if (isUnitPriceMode)
                {
                    var prices = points.Select(p => p.Value).ToList();
                    kpi1Label = "Средняя";
                    kpi1Value = FormatDecimalMoney(prices.Average(), sign);
                    kpi2Label = "Минимум";
                    kpi2Value = FormatDecimalMoney(prices.Min(), sign);
                    kpi3Label = "Максимум";
                    kpi3Value = FormatDecimalMoney(prices.Max(), sign);
                }
                else
                {
                    kpi1Label = "Среднее / мес";
                    kpi1Value = FormatShortMoney(avgPerMonth, sign);

                    if (periodDistance > 0)
                    {
                        decimal costPerUnit = currencyGroup.Amount / (decimal)periodDistance;
                        kpi2Label = $"Цена 1 {distanceUnit}";
                        kpi2Value = FormatDecimalMoney(costPerUnit, sign);
                    }
                    else
                    {
                        kpi2Label = "Макс. статья";
                        kpi2Value = points.OrderByDescending(p => p.Value).First().ShortLabel;
                    }

                    kpi3Label = "Средний чек";
                    kpi3Value = FormatShortMoney(avgCheck, sign);
                }

                string centerTotal = isUnitPriceMode
                    ? FormatDecimalMoney(points.Average(p => p.Value), sign)
                    : FormatShortMoney(currencyGroup.Amount, sign);

                string centerSub = isUnitPriceMode
                    ? $"средн. за 1 {volumeUnit}"
                    : $"{currencyGroup.RecordsCount} опер.";

                CurrencyCharts.Add(new CurrencyChartBlock
                {
                    CurrencySign = sign,
                    HeaderTitle = SelectedReportType,
                    TotalText = isUnitPriceMode
                        ? $"Заправок в расчёте: {points.Count}"
                        : $"Итого: {currencyGroup.FormattedAmount}",
                    IsDonutChart = SelectedChartStyle == StyleDonut,
                    CenterTotalText = centerTotal,
                    CenterSubText = centerSub,
                    Kpi1Label = kpi1Label,
                    Kpi1Value = kpi1Value,
                    Kpi2Label = kpi2Label,
                    Kpi2Value = kpi2Value,
                    Kpi3Label = kpi3Label,
                    Kpi3Value = kpi3Value,
                    Chart = chart,
                    LegendItems = legend
                });
            }

            HasChartData = CurrencyCharts.Count > 0;
            HasNoData = !HasChartData;
        }

        private double UpdateUnitsSummary(List<Refill> refills, List<Repair> repairs)
        {
            string fallbackVolume = _currentFullVehicleData?.UnitVolume ?? "л";
            string fallbackDistance = _currentFullVehicleData?.UnitDistance ?? "км";

            string volumeText = MultiUnitFormatter.FormatUnitsSimultaneously(
                refills.Select(r => (r.VolumeLiters, (string?)fallbackVolume)),
                fallbackVolume,
                "N1");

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

            return distanceRecords.FirstOrDefault().Value;
        }

        // --- ПОДГОТОВКА ТОЧЕК ДАННЫХ ---
        private record ChartPoint(string ShortLabel, string FullLabel, decimal Value, string ColorHex, string SubInfo);

        private List<ChartPoint> BuildDataPoints(
            List<Refill> refills,
            List<Repair> repairs,
            List<RegularExpense> expenses,
            string currencySign,
            string volumeUnit)
        {
            switch (SelectedReportType)
            {
                case ReportFuelPrice:
                    return refills
                        .Where(r => r.Cost > 0 && r.VolumeLiters > 0)
                        .OrderBy(r => r.DateRefill)
                        .TakeLast(12)
                        .Select(r =>
                        {
                            decimal unitPrice = r.Cost / (decimal)r.VolumeLiters;
                            return new ChartPoint(
                                r.DateRefill.ToString("dd.MM", RuCulture),
                                $"{r.DateRefill:dd.MM.yyyy} • {r.GasStationName ?? "АЗС"}",
                                unitPrice,
                                _paletteHex[0],
                                $"{r.VolumeLiters:N1} {volumeUnit} за {FormatMoney(r.Cost, currencySign)}");
                        })
                        .ToList();

                case ReportFuelMonthly:
                    return BuildMonthlyPoints(
                        refills.Select(r => (r.DateRefill, r.Cost)),
                        _paletteHex[0]);

                case ReportMonthlyAll:
                    return BuildMonthlyPoints(
                        refills.Select(r => (r.DateRefill, r.Cost))
                            .Concat(repairs.Select(r => (r.DateRepair, r.Cost)))
                            .Concat(expenses.Select(e => (e.DateExpense, e.Cost))),
                        _paletteHex[2]);

                case ReportRepairs:
                    return repairs
                        .Where(r => r.Cost > 0)
                        .GroupBy(r => r.RepairType?.TitleRepair ?? "Прочий ремонт")
                        .Select(g => new { Label = g.Key, Sum = g.Sum(x => x.Cost), Count = g.Count() })
                        .OrderByDescending(x => x.Sum)
                        .Select((x, i) => new ChartPoint(
                            ShortenLabel(x.Label),
                            x.Label,
                            x.Sum,
                            _paletteHex[i % _paletteHex.Length],
                            $"{x.Count} зап."))
                        .ToList();

                case ReportExpenses:
                    return expenses
                        .Where(e => e.Cost > 0)
                        .GroupBy(e => e.Category)
                        .Select(g => new { Label = g.Key.GetExpenseCategoryName(), Sum = g.Sum(x => x.Cost), Count = g.Count() })
                        .OrderByDescending(x => x.Sum)
                        .Select((x, i) => new ChartPoint(
                            ShortenLabel(x.Label),
                            x.Label,
                            x.Sum,
                            _paletteHex[i % _paletteHex.Length],
                            $"{x.Count} зап."))
                        .ToList();

                default: // ReportOverview
                    var list = new List<ChartPoint>();
                    decimal fuelSum = refills.Sum(r => r.Cost);
                    decimal repairSum = repairs.Sum(r => r.Cost);
                    decimal expenseSum = expenses.Sum(e => e.Cost);

                    if (fuelSum > 0)
                        list.Add(new ChartPoint("Топливо", "Топливо", fuelSum, _paletteHex[0], $"{refills.Count} зап."));
                    if (repairSum > 0)
                        list.Add(new ChartPoint("Ремонты", "Ремонты", repairSum, _paletteHex[1], $"{repairs.Count} зап."));
                    if (expenseSum > 0)
                        list.Add(new ChartPoint("Прочее", "Прочие расходы", expenseSum, _paletteHex[2], $"{expenses.Count} зап."));
                    return list;
            }
        }

        private List<ChartPoint> BuildMonthlyPoints(IEnumerable<(DateTime Date, decimal Cost)> records, string colorHex)
        {
            return records
                .Where(r => r.Cost > 0)
                .GroupBy(r => new { r.Date.Year, r.Date.Month })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                .TakeLast(12)
                .Select(g =>
                {
                    var dt = new DateTime(g.Key.Year, g.Key.Month, 1);
                    string full = dt.ToString("MMMM yyyy", RuCulture);
                    full = char.ToUpper(full[0]) + full[1..];
                    return new ChartPoint(
                        dt.ToString("MMM", RuCulture),
                        full,
                        g.Sum(x => x.Cost),
                        colorHex,
                        $"{g.Count()} опер.");
                })
                .ToList();
        }

        // --- КОНСТРУКТОР ГРАФИКА ПО ВЫБРАННОМУ СТИЛЮ ---
        private static Chart CreateStyledChart(
            List<ChartPoint> points,
            string style,
            string currencySign,
            bool isUnitPriceMode)
        {
            var axisColor = SKColor.Parse("#8E95A5");

            var entries = points.Select(p =>
            {
                var color = SKColor.Parse(p.ColorHex);
                return new ChartEntry((float)p.Value)
                {
                    Label = p.ShortLabel,
                    ValueLabel = isUnitPriceMode
                        ? FormatDecimalMoney(p.Value, currencySign)
                        : FormatShortMoney(p.Value, currencySign),
                    Color = color,
                    TextColor = axisColor,
                    ValueLabelColor = color
                };
            }).ToList();

            return style switch
            {
                StyleLine => new LineChart
                {
                    Entries = entries,
                    BackgroundColor = SKColors.Transparent,
                    LineMode = LineMode.Spline,
                    LineSize = 8f,
                    PointMode = PointMode.Circle,
                    PointSize = 14f,
                    LineAreaAlpha = 55,
                    LabelTextSize = 26f,
                    LabelOrientation = Orientation.Horizontal,
                    ValueLabelOrientation = Orientation.Horizontal,
                    Margin = 20f,
                    IsAnimated = true,
                    AnimationDuration = TimeSpan.FromMilliseconds(450)
                },

                StyleBar => new BarChart
                {
                    Entries = entries,
                    BackgroundColor = SKColors.Transparent,
                    LabelTextSize = 26f,
                    LabelOrientation = Orientation.Horizontal,
                    ValueLabelOrientation = Orientation.Horizontal,
                    Margin = 20f,
                    IsAnimated = true,
                    AnimationDuration = TimeSpan.FromMilliseconds(450)
                },

                StyleRadial => new RadialGaugeChart
                {
                    Entries = entries,
                    BackgroundColor = SKColors.Transparent,
                    LineSize = 18f,
                    LabelTextSize = 26f,
                    IsAnimated = true,
                    AnimationDuration = TimeSpan.FromMilliseconds(450)
                },

                _ => new DonutChart
                {
                    Entries = entries,
                    BackgroundColor = SKColors.Transparent,
                    LabelMode = LabelMode.None,
                    HoleRadius = 0.66f,
                    IsAnimated = true,
                    AnimationDuration = TimeSpan.FromMilliseconds(450)
                }
            };
        }

        private static List<ChartLegendItem> BuildLegend(
            List<ChartPoint> points,
            string currencySign,
            bool isUnitPriceMode)
        {
            decimal total = points.Sum(x => x.Value);
            decimal max = points.Max(x => x.Value);

            return points.Select(p =>
            {
                double percent = total > 0 ? (double)(p.Value / total * 100m) : 0;
                double ratio = isUnitPriceMode
                    ? (max > 0 ? (double)(p.Value / max) : 0)
                    : (total > 0 ? (double)(p.Value / total) : 0);

                return new ChartLegendItem
                {
                    Title = p.FullLabel,
                    SubInfo = p.SubInfo,
                    FormattedAmount = isUnitPriceMode
                        ? FormatDecimalMoney(p.Value, currencySign)
                        : FormatMoney(p.Value, currencySign),
                    PercentText = isUnitPriceMode ? string.Empty : $"{percent:F0}%",
                    Ratio = Math.Clamp(ratio, 0.02, 1.0),
                    ColorHex = p.ColorHex
                };
            }).ToList();
        }

        private static string ShortenLabel(string text) =>
            text.Length > 10 ? text[..9] + "…" : text;

        private static string FormatMoney(decimal amount, string currencySign) =>
            $"{amount.ToString("N0", RuCulture)} {currencySign}".Trim();

        private static string FormatDecimalMoney(decimal amount, string currencySign) =>
            $"{amount.ToString("N2", RuCulture)} {currencySign}".Trim();

        private static string FormatShortMoney(decimal amount, string currencySign) =>
            amount >= 10000
                ? $"{amount / 1000m:0.#}k {currencySign}".Trim()
                : $"{amount.ToString("N0", RuCulture)} {currencySign}".Trim();
    }

    public class ChartLegendItem
    {
        public string Title { get; set; } = string.Empty;
        public string SubInfo { get; set; } = string.Empty;
        public bool HasSubInfo => !string.IsNullOrWhiteSpace(SubInfo);
        public string FormattedAmount { get; set; } = string.Empty;
        public string PercentText { get; set; } = string.Empty;
        public double Ratio { get; set; }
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

        public bool IsDonutChart { get; set; }
        public string CenterTotalText { get; set; } = string.Empty;
        public string CenterSubText { get; set; } = string.Empty;

        public string Kpi1Label { get; set; } = string.Empty;
        public string Kpi1Value { get; set; } = string.Empty;
        public string Kpi2Label { get; set; } = string.Empty;
        public string Kpi2Value { get; set; } = string.Empty;
        public string Kpi3Label { get; set; } = string.Empty;
        public string Kpi3Value { get; set; } = string.Empty;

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